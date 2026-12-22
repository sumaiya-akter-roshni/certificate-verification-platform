using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.BulkUploads;

/// <summary>
/// One step of "approve all" (US-14): the next waiting certificate of the batch, approved in a transaction of its own
/// exactly as one approval is (<see cref="CertificateIssuer"/>), and counted in the same transaction. A certificate that
/// somebody approved, rejected or changed meanwhile is left as it is. When none is left, the batch is complete.
/// A failure (signing down, the ledger busy) rolls the step back and is thrown, so the worker tries it again.
/// </summary>
public sealed class BatchApprovalStepHandler(
    IBatchApprovalRepository approvals,
    ICertificateRepository certificates,
    CertificateIssuer issuer,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <returns>True when more certificates may be waiting; false when the batch is complete or is not being approved.</returns>
    public async Task<bool> HandleAsync(Guid uploadId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var approval = await approvals.FindRunningForUpdateAsync(uploadId, cancellationToken);
        if (approval is null)
        {
            return false;
        }

        if (await approvals.NextWaitingAsync(approval, cancellationToken) is { } next)
        {
            // Read again, tracked: a change after this read fails the save on the row version, and the step is tried again.
            var certificate = await certificates.FindForUpdateAsync(next, cancellationToken);
            if (certificate is { Status: CertificateStatus.PendingApproval } && certificate.SubmittedAt <= approval.StartedAt
                && certificate.CreatedById != approval.ApproverId)
            {
                approval.ApprovedRows += 1; // saved with the certificate and its audit entry
                await issuer.IssueAsync(certificate, approval.ApproverId, cancellationToken);
            }

            await approvals.SaveAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        approval.Status = BatchApprovalStatus.Completed;
        approval.CompletedAt = clock.GetUtcNow();
        await audit.WriteAsync(
            new AuditEntry(
                AuditActions.ApproveBatchCompleted, AuditEntities.BulkUpload, uploadId.ToString(),
                new { approved = approval.ApprovedRows, total = approval.TotalRows, skipped = approval.SkippedRows },
                ActorId: approval.ApproverId),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return false;
    }
}
