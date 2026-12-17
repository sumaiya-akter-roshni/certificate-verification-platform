namespace CertVerify.Domain.BulkUploads;

/// <summary>Why one row of an uploaded file was rejected.</summary>
public class BulkUploadRowError
{
    public long Id { get; init; }
    public Guid BulkUploadId { get; init; }
    public int RowNumber { get; init; }
    public required string ColumnName { get; init; }
    public required string Message { get; init; }
}
