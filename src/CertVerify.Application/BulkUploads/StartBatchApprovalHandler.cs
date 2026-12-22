using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;

namespace CertVerify.Application.BulkUploads;

public sealed record BatchApprovalResult(UploadActionStatus Status, BatchApprovalSummary? Approval = null, string? Message = null);

/// <summary>
/// US-14: an Approver starts "approve all" for the certificates of an upload that wait for approval. They are approved
/// one at a time in the background (<see cref="BatchApprovalStepHandler"/>), each numbered and signed on its own.
/// The ones the Approver created are left for another Approver and counted.
/// </summary>
public sealed class StartBatchApprovalHandler(
    IBatchApprovalRepository approvals,
    IBatchApprovalReader reader,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IApprovalQueue queue,
    TimeProvider clock)
{
    public async Task<BatchApprovalResult> HandleAsync(Guid uploadId, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Approving a batch needs a logged-in user.");

        // Before the count: a certificate sent after this moment waits for the next run (see BatchApprovalStepHandler).
        var startedAt = clock.GetUtcNow();
        await using (var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            var upload = await approvals.FindUploadForUpdateAsync(uploadId, cancellationToken);
            if (upload is null)
            {
                return new BatchApprovalResult(UploadActionStatus.NotFound, Message: "This upload does not exist.");
            }

            // A read of the last committed rows, but safe: every start takes the lock on the upload above first.
            if (await approvals.IsApprovingAsync(uploadId, cancellationToken))
            {
                return Refused("This batch is being approved already.");
            }

            var (waiting, own) = await approvals.CountWaitingAsync(uploadId, userId, cancellationToken);
            if (waiting == 0)
            {
                return Refused("No certificate of this batch is waiting for approval.");
            }

            if (waiting == own)
            {
                return Refused("You created every certificate of this batch that waits for approval, so another Approver must approve them.");
            }

            approvals.Add(new BatchApproval
            {
                Id = Guid.NewGuid(),
                BulkUploadId = uploadId,
                ApproverId = userId,
                Status = BatchApprovalStatus.Approving,
                TotalRows = waiting - own,
                SkippedRows = own,
                StartedAt = startedAt,
            });
            await audit.WriteAsync(
                new AuditEntry(AuditActions.ApproveBatch, AuditEntities.BulkUpload, uploadId.ToString(), new { upload.FileName, rows = waiting - own, skipped = own }),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // Read before the work is woken, so the answer always shows it as it starts.
        var started = await reader.LatestAsync(uploadId, cancellationToken);
        queue.Wake();
        return new BatchApprovalResult(UploadActionStatus.Done, started);
    }

    private static BatchApprovalResult Refused(string message) => new(UploadActionStatus.WrongStatus, Message: message);
}
