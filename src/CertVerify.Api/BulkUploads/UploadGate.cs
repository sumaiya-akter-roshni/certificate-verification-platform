using System.Threading.RateLimiting;

namespace CertVerify.Api.BulkUploads;

/// <summary>
/// Checking a file of 10 MB takes tens of megabytes of memory, and the host has 256 MB. So only a few files are
/// checked at once, and each person may upload a limited number of files an hour. The API's rate limits count by
/// address and come before the login is read, so they cannot do this. Public for the tests, which fill it.
/// </summary>
public sealed class UploadGate : IDisposable
{
    public const int ChecksAtOnce = 2;
    private const int DefaultUploadsPerHour = 30;

    private readonly SemaphoreSlim _checks = new(ChecksAtOnce, ChecksAtOnce);
    private readonly PartitionedRateLimiter<Guid> _perPerson;

    public UploadGate(IConfiguration configuration)
    {
        UploadsPerHour = configuration.GetValue("RateLimits:UploadsPerHour", DefaultUploadsPerHour);
        _perPerson = PartitionedRateLimiter.Create<Guid, Guid>(person => RateLimitPartition.GetFixedWindowLimiter(
            person,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = UploadsPerHour, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    }

    public int UploadsPerHour { get; }

    /// <summary>A place among the files that are checked at once, or null when all are taken. Dispose it when the check ends.</summary>
    public IDisposable? TryStartCheck() => _checks.Wait(0) ? new Place(_checks) : null;

    /// <summary>Counts one upload of the person. Null when they may upload now, otherwise how long they must wait.</summary>
    public TimeSpan? WaitBeforeUpload(Guid person)
    {
        using var lease = _perPerson.AttemptAcquire(person);
        if (lease.IsAcquired)
        {
            return null;
        }

        return lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromHours(1);
    }

    public void Dispose()
    {
        _checks.Dispose();
        _perPerson.Dispose();
    }

    private sealed class Place(SemaphoreSlim checks) : IDisposable
    {
        private int _isFree;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isFree, 1) == 0)
            {
                checks.Release();
            }
        }
    }
}
