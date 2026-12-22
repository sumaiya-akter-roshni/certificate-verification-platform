using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.BulkUploads;

public interface IBulkUploadRepository
{
    /// <summary>Saves the upload at once, so its rows can refer to it.</summary>
    Task AddAsync(BulkUpload upload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the checked rows of an upload that is already saved, in the transaction that is open. Thousands of rows
    /// go in one bulk copy, not one command each.
    /// </summary>
    Task AddRowsAsync(IReadOnlyList<BulkUploadRow> rows, IReadOnlyList<BulkUploadRowError> errors, CancellationToken cancellationToken = default);

    /// <summary>
    /// Previewed (or Failed, to try again) becomes Importing, if rows are left to import. False when the upload was
    /// in another state, for example because the Issuer pressed the button twice.
    /// </summary>
    Task<bool> StartImportAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The uploads whose import has not finished, oldest first: the work list of the import.</summary>
    Task<IReadOnlyList<Guid>> ImportingAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The upload, tracked, and locked until the transaction ends, so that two servers never import the same batch.
    /// </summary>
    Task<BulkUpload?> FindForImportAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The valid rows not imported yet with the lowest row numbers.</summary>
    Task<IReadOnlyList<BulkUploadRow>> NextRowsAsync(Guid id, int count, CancellationToken cancellationToken = default);

    /// <summary>The rows, up to <paramref name="lastRow"/>, whose exam and roll a saved certificate has now.</summary>
    Task<IReadOnlySet<int>> RowsWithSavedRollAsync(Guid id, int lastRow, CancellationToken cancellationToken = default);

    /// <summary>
    /// In the transaction that is open: saves the drafts and the reasons of the skipped rows, and removes the rows up
    /// to <paramref name="lastRow"/>, so that none is imported twice. Thousands of rows go in one bulk copy.
    /// </summary>
    Task ImportRowsAsync(Guid id, int lastRow, IReadOnlyList<Certificate> drafts, IReadOnlyList<BulkUploadRowError> skipped, CancellationToken cancellationToken = default);

    Task<bool> HasRowsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Importing becomes Failed: the import stopped on errors and waits for the Issuer to start it again.</summary>
    Task MarkFailedAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends every draft of the upload that <paramref name="creatorId"/> made for approval, in one command.
    /// Returns those it sent, and whether each was rejected before.
    /// </summary>
    Task<IReadOnlyList<SentDraft>> SubmitDraftsAsync(Guid id, Guid creatorId, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Saves the changes to the tracked upload.</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);
}

/// <summary>A draft that the sending of a whole upload sent for approval.</summary>
public sealed record SentDraft(Guid Id, string RollNo, bool WasRejected);
