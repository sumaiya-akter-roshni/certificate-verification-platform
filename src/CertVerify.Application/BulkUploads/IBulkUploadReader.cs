using CertVerify.Application.Common;

namespace CertVerify.Application.BulkUploads;

/// <summary>What the preview of an upload shows (FR-BULK-04).</summary>
public interface IBulkUploadReader
{
    /// <summary>Newest first.</summary>
    Task<PagedResult<BulkUploadSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<BulkUploadSummary?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>By row, then in the order of the template's columns. Null when the upload does not exist.</summary>
    Task<PagedResult<RowError>?> ListErrorsAsync(Guid id, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Every reason, in the order of <see cref="ListErrorsAsync"/>, for the error report. Read as it is written out.</summary>
    IAsyncEnumerable<RowError> AllErrorsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>By row. Null when the upload does not exist.</summary>
    Task<PagedResult<PreviewRow>?> ListRowsAsync(Guid id, int page, int pageSize, CancellationToken cancellationToken = default);
}
