namespace CertVerify.Application.BulkUploads;

/// <summary>Wakes the import that runs in the background, so that it starts at once and not at its next look.</summary>
public interface IImportQueue
{
    void Wake();
}

/// <summary>How many rows one transaction of the import makes into drafts. Small enough for 256 MB and a short lock.</summary>
public sealed record ImportSettings(int BatchSize = ImportSettings.DefaultBatchSize)
{
    public const int DefaultBatchSize = 500;
}
