using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;

namespace CertVerify.Application.BulkUploads;

public sealed record SubmitUploadResult(UploadActionStatus Status, int Submitted = 0, string? Message = null);

/// <summary>
/// The Issuer sends every draft of an import for approval at once, as US-05 does for one draft. Drafts sent or
/// deleted one by one before are left as they are. An Approver then sees them in the queue (US-14).
/// </summary>
public sealed class SubmitUploadHandler(
    IBulkUploadRepository uploads,
    IBulkUploadReader reader,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<SubmitUploadResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Sending drafts needs a logged-in user.");
        switch (await reader.FindAsync(id, cancellationToken))
        {
            case null:
                return new SubmitUploadResult(UploadActionStatus.NotFound);
            case { UploadedById: var uploader } when uploader != userId:
                return new SubmitUploadResult(UploadActionStatus.NotUploader, Message: "Only the person who uploaded this file can send its drafts.");
            case { Status: not BulkUploadStatus.Completed }:
                return new SubmitUploadResult(UploadActionStatus.WrongStatus, Message: "The import of this file has not finished.");
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var sent = await uploads.SubmitDraftsAsync(id, userId, clock.GetUtcNow(), cancellationToken);
        await audit.WriteManyAsync(
            sent.Select(draft => new AuditEntry(
                    AuditActions.Submit, AuditEntities.Certificate, draft.Id.ToString(),
                    new { rollNo = draft.RollNo, resubmitted = draft.WasRejected, bulkUploadId = id }))
                .ToList(),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SubmitUploadResult(UploadActionStatus.Done, sent.Count);
    }
}
