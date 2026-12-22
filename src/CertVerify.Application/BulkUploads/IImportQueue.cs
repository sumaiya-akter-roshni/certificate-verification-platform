namespace CertVerify.Application.BulkUploads;

/// <summary>Wakes the import that runs in the background, so that it starts at once and not at its next look.</summary>
public interface IImportQueue
{
    void Wake();
}

/// <summary>
/// How the import runs: how many rows one transaction makes into drafts (small enough for 256 MB and a short lock),
/// and how long it waits before it tries a failed batch again. A wrong value stops the API when it starts: a batch of
/// no rows would never finish an import.
/// </summary>
public sealed record ImportSettings
{
    public const int DefaultBatchSize = 500;

    /// <summary>A whole file (NFR-PERF-02).</summary>
    public const int MostBatchSize = 10_000;

    public static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(10);

    public ImportSettings(int batchSize = DefaultBatchSize, TimeSpan? retryAfter = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, MostBatchSize);
        var wait = retryAfter ?? DefaultRetryAfter;
        ArgumentOutOfRangeException.ThrowIfLessThan(wait, TimeSpan.Zero, nameof(retryAfter));
        BatchSize = batchSize;
        RetryAfter = wait;
    }

    public int BatchSize { get; }

    public TimeSpan RetryAfter { get; }
}
