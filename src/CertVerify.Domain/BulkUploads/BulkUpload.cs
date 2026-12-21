namespace CertVerify.Domain.BulkUploads;

/// <summary>
/// One uploaded Excel or CSV file and its progress. The file is not kept: its checked rows are, in
/// <see cref="BulkUploadRow"/> and <see cref="BulkUploadRowError"/>. <see cref="FileHash"/> (SHA-256) proves which file it was.
/// </summary>
public class BulkUpload
{
    public Guid Id { get; set; }
    public required string FileName { get; set; }
    public required byte[] FileHash { get; set; }
    public Guid UploadedById { get; set; }
    public BulkUploadStatus Status { get; set; }
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    public int ImportedRows { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
