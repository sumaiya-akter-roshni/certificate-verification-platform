using CertVerify.Domain.BulkUploads;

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
}
