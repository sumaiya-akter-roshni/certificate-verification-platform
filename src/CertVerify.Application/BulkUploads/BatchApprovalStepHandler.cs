using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Application.Users;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;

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
    IStaffAccounts staff,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public const string NoLongerApprover = "The Approver may no longer approve certificates.";
    public const string FailedTooOften = "A certificate could not be approved 3 times in a row.";

    /// <returns>True when more certificates may be waiting; false when the batch is complete or is not being approved.</returns>
    public async Task<bool> HandleAsync(Guid uploadId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var approval = await approvals.FindRunningForUpdateAsync(uploadId, cancellationToken);
        if (approval is null)
        {
            return false;
        }

        if (await approvals.NextWaitingAsync(approval, cancellationToken) is not { } next)
        {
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

        // Asked at every certificate, because a run can last long and goes on after a restart: switching an account
        // off or taking its role away stops its approvals at once, as it ends its sessions.
        if (!await MayApproveAsync(approval.ApproverId, cancellationToken))
        {
            await StopAsync(approval, NoLongerApprover, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        // Read again, tracked: a change after this read fails the save on the row version.
        var certificate = await certificates.FindForUpdateAsync(next, cancellationToken);
        if (certificate is { Status: CertificateStatus.PendingApproval } && certificate.SubmittedAt <= approval.StartedAt
            && certificate.CreatedById != approval.ApproverId)
        {
            approval.ApprovedRows += 1; // saved with the certificate and its audit entry

            // A certificate sent in the moment the run started may not have been counted; the total grows with it.
            approval.TotalRows = Math.Max(approval.TotalRows, approval.ApprovedRows);
            try
            {
                await issuer.IssueAsync(certificate, approval.ApproverId, cancellationToken);
            }
            catch (ConcurrencyConflictException)
            {
                // Somebody changed it meanwhile: nothing of this step is kept (the transaction rolls back), and the
                // next step reads it again. Not a failure of the run.
                return true;
            }
        }

        await approvals.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>Stops the running "approve all" of the upload. What it approved stays approved; an Approver can start it again.</summary>
    public async Task StopAsync(Guid uploadId, string reason, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (await approvals.FindRunningForUpdateAsync(uploadId, cancellationToken) is { } approval)
        {
            await StopAsync(approval, reason, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task<bool> MayApproveAsync(Guid approverId, CancellationToken cancellationToken) =>
        await staff.FindAsync(approverId, cancellationToken) is { State: StaffState.Active } approver
        && approver.Roles.Any(role => role is StaffRoles.Approver or StaffRoles.SuperAdmin);

    private async Task StopAsync(BatchApproval approval, string reason, CancellationToken cancellationToken)
    {
        approval.Status = BatchApprovalStatus.Failed;
        approval.CompletedAt = clock.GetUtcNow();
        await audit.WriteAsync(
            new AuditEntry(
                AuditActions.ApproveBatchFailed, AuditEntities.BulkUpload, approval.BulkUploadId.ToString(),
                new { approved = approval.ApprovedRows, total = approval.TotalRows, skipped = approval.SkippedRows, reason },
                ActorId: approval.ApproverId),
            cancellationToken);
    }
}
