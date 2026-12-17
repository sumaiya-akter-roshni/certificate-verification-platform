namespace CertVerify.Domain.BulkUploads;

public enum BulkUploadStatus : short
{
    Validating = 0,
    Previewed = 1,
    Importing = 2,
    Completed = 3,
    Failed = 4,
}
