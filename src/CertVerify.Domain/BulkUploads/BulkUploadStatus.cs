namespace CertVerify.Domain.BulkUploads;

/// <summary>
/// `Previewed`: the rows are checked, and the import can start. `Importing`: the valid rows are becoming drafts.
/// `Completed`: the import is finished. `Failed`: the import stopped, and it can be started again. `Validating` is not used now.
/// </summary>
public enum BulkUploadStatus : short
{
    Validating = 0,
    Previewed = 1,
    Importing = 2,
    Completed = 3,
    Failed = 4,
}
