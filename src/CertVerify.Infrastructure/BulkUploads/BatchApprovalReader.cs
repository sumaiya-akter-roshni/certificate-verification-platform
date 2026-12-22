using CertVerify.Application.BulkUploads;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.BulkUploads;

internal sealed class BatchApprovalReader(CertVerifyDbContext db) : IBatchApprovalReader
{
    public async Task<PagedResult<BatchSummary>> ListAsync(Guid readerId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var waiting = db.Certificates.Where(c => c.Status == CertificateStatus.PendingApproval);
        var batches = db.BulkUploads.AsNoTracking().Where(u =>
            waiting.Any(c => c.BulkUploadId == u.Id)
            || db.BatchApprovals.Any(a => a.BulkUploadId == u.Id && a.Status == BatchApprovalStatus.Approving));

        var total = await batches.CountAsync(cancellationToken);
        var rows = await batches
            .OrderByDescending(u => u.UploadedAt).ThenByDescending(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.FileName,
                UploadedBy = db.Users.Where(user => user.Id == u.UploadedById).Select(user => user.FullName).FirstOrDefault(),
                u.UploadedAt,
                Pending = waiting.Count(c => c.BulkUploadId == u.Id),
                Own = waiting.Count(c => c.BulkUploadId == u.Id && c.CreatedById == readerId),
            })
            .ToListAsync(cancellationToken);

        // A batch has few runs, so all of them for one page are read and the newest picked here.
        var ids = rows.Select(r => r.Id).ToList();
        var runs = await Summaries(db.BatchApprovals.Where(a => ids.Contains(a.BulkUploadId))).ToListAsync(cancellationToken);
        var newest = runs
            .GroupBy(a => a.BulkUploadId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id).First());

        var items = rows
            .Select(r => new BatchSummary(r.Id, r.FileName, r.UploadedBy, r.UploadedAt, r.Pending, r.Own, newest.GetValueOrDefault(r.Id)))
            .ToList();
        return new PagedResult<BatchSummary>(items, page, pageSize, total);
    }

    public Task<BatchApprovalSummary?> LatestAsync(Guid uploadId, CancellationToken cancellationToken = default) =>
        Summaries(db.BatchApprovals.Where(a => a.BulkUploadId == uploadId).OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id))
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<BatchApprovalSummary> Summaries(IQueryable<BatchApproval> approvals) =>
        from a in approvals.AsNoTracking()
        select new BatchApprovalSummary(
            a.Id, a.BulkUploadId, a.Status, a.TotalRows, a.ApprovedRows, a.SkippedRows, a.StartedAt, a.CompletedAt, a.ApproverId,
            db.Users.Where(user => user.Id == a.ApproverId).Select(user => user.FullName).FirstOrDefault());
}
