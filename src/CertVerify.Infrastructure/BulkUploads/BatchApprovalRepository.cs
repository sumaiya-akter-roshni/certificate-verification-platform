using CertVerify.Application.BulkUploads;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.BulkUploads;

internal sealed class BatchApprovalRepository(CertVerifyDbContext db) : IBatchApprovalRepository
{
    private const short Running = (short)BatchApprovalStatus.Approving;

    /// <summary>UPDLOCK holds the row until the transaction ends, so a second Approver waits and then sees the first run.</summary>
    public Task<BulkUpload?> FindUploadForUpdateAsync(Guid uploadId, CancellationToken cancellationToken = default) =>
        db.BulkUploads
            .FromSql($"SELECT * FROM BulkUploads WITH (UPDLOCK, ROWLOCK) WHERE Id = {uploadId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsApprovingAsync(Guid uploadId, CancellationToken cancellationToken = default) =>
        db.BatchApprovals.AnyAsync(a => a.BulkUploadId == uploadId && a.Status == BatchApprovalStatus.Approving, cancellationToken);

    public async Task<(int Waiting, int Own)> CountWaitingAsync(Guid uploadId, Guid userId, CancellationToken cancellationToken = default)
    {
        var counts = await db.Certificates
            .Where(c => c.BulkUploadId == uploadId && c.Status == CertificateStatus.PendingApproval)
            .GroupBy(_ => 1)
            .Select(g => new { Waiting = g.Count(), Own = g.Count(c => c.CreatedById == userId) })
            .SingleOrDefaultAsync(cancellationToken);
        return counts is null ? (0, 0) : (counts.Waiting, counts.Own);
    }

    public void Add(BatchApproval approval) => db.BatchApprovals.Add(approval);

    public async Task<IReadOnlyList<Guid>> ApprovingAsync(CancellationToken cancellationToken = default) =>
        await db.BatchApprovals.AsNoTracking()
            .Where(a => a.Status == BatchApprovalStatus.Approving)
            .OrderBy(a => a.StartedAt)
            .Select(a => a.BulkUploadId)
            .ToListAsync(cancellationToken);

    /// <summary>Tracked and locked: a second server waits for the step of the first, then takes the next certificate.</summary>
    public Task<BatchApproval?> FindRunningForUpdateAsync(Guid uploadId, CancellationToken cancellationToken = default) =>
        db.BatchApprovals
            .FromSql($"SELECT * FROM BatchApprovals WITH (UPDLOCK, ROWLOCK) WHERE BulkUploadId = {uploadId} AND Status = {Running}")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Guid?> NextWaitingAsync(BatchApproval approval, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(approval);
        return await db.Certificates.AsNoTracking()
            .Where(c => c.BulkUploadId == approval.BulkUploadId && c.Status == CertificateStatus.PendingApproval
                && c.SubmittedAt <= approval.StartedAt && c.CreatedById != approval.ApproverId)
            .OrderBy(c => c.RollNo).ThenBy(c => c.Id)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task MarkFailedAsync(Guid uploadId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        db.BatchApprovals
            .Where(a => a.BulkUploadId == uploadId && a.Status == BatchApprovalStatus.Approving)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Status, BatchApprovalStatus.Failed).SetProperty(a => a.CompletedAt, now), cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
}
