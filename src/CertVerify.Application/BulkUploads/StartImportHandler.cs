using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;

namespace CertVerify.Application.BulkUploads;

public enum UploadActionStatus
{
    Done,
    NotFound,
    NotUploader,
    WrongStatus,
}

public sealed record ImportResult(UploadActionStatus Status, BulkUploadSummary? Upload = null, string? Message = null);

/// <summary>
/// US-13: the Issuer who uploaded a file starts the import of its valid rows. The rows become drafts in the
/// background (<see cref="ImportBatchHandler"/>), because 10,000 of them take longer than a request should.
/// </summary>
public sealed class StartImportHandler(
    IBulkUploadRepository uploads,
    IBulkUploadReader reader,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IImportQueue queue)
{
    public async Task<ImportResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Importing an upload needs a logged-in user.");
        var upload = await reader.FindAsync(id, cancellationToken);
        if (Refusal(upload, userId) is { } refused)
        {
            return refused;
        }

        await using (var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            if (!await uploads.StartImportAsync(id, cancellationToken))
            {
                return new ImportResult(UploadActionStatus.WrongStatus, Message: "This file is being imported already.");
            }

            await audit.WriteAsync(
                new AuditEntry(AuditActions.Import, AuditEntities.BulkUpload, id.ToString(), new { upload!.FileName, rows = upload.ValidRows - upload.ImportedRows - upload.SkippedRows }),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // Read before the import is woken, so the answer always shows it as it starts.
        var started = await reader.FindAsync(id, cancellationToken);
        queue.Wake();
        return new ImportResult(UploadActionStatus.Done, started);
    }

    private static ImportResult? Refusal(BulkUploadSummary? upload, Guid userId) => upload switch
    {
        null => new ImportResult(UploadActionStatus.NotFound),
        { UploadedById: var uploader } when uploader != userId =>
            new ImportResult(UploadActionStatus.NotUploader, Message: "Only the person who uploaded this file can import it."),
        { Status: BulkUploadStatus.Importing } => new ImportResult(UploadActionStatus.WrongStatus, Message: "This file is being imported already."),
        { Status: BulkUploadStatus.Completed } => new ImportResult(UploadActionStatus.WrongStatus, Message: "This file was imported already."),
        { Status: not (BulkUploadStatus.Previewed or BulkUploadStatus.Failed) } =>
            new ImportResult(UploadActionStatus.WrongStatus, Message: $"This file is {upload.Status}, not Previewed."),
        _ when upload.ValidRows - upload.ImportedRows - upload.SkippedRows <= 0 =>
            new ImportResult(UploadActionStatus.WrongStatus, Message: "No row of this file can become a draft."),
        _ => null,
    };
}
