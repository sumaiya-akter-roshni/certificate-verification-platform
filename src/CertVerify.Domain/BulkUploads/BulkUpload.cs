namespace CertVerify.Domain.BulkUploads;

/// <summary>One uploaded Excel or CSV file and its progress. The file itself is in object storage.</summary>
public class BulkUpload
{
    public Guid Id { get; set; }
    public required string FileName { get; set; }
    public required string StoragePath { get; set; }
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
