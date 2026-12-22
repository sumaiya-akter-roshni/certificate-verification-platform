using CertVerify.Domain.Ledger;
using Microsoft.Extensions.Logging;

namespace CertVerify.Application.Ledger;

/// <summary>S14: after a healthy check, publishes the root of every finished day that has none yet.</summary>
public sealed class PublishDailyRootsHandler(IMerkleRoots roots, TimeProvider clock, ILogger<PublishDailyRootsHandler> logger)
{
    /// <returns>The roots published now.</returns>
    public async Task<IReadOnlyList<DailyMerkleRoot>> HandleAsync(LedgerCheck check, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (!check.IsHealthy)
        {
            return [];
        }

        var publishedUpTo = await roots.PublishedUpToAsync(cancellationToken);
        if (publishedUpTo >= check.EntriesChecked)
        {
            return [];
        }

        var leaves = await roots.ReadLeavesAsync(publishedUpTo, check.EntriesChecked, cancellationToken);
        var added = DailyRoots.Build(leaves, publishedUpTo, check.EntriesChecked, check.CheckedAt, clock.GetUtcNow());
        if (added.Count > 0)
        {
            await roots.AddAsync(added, cancellationToken);
            logger.LogInformation("Published the ledger roots of {Days} day(s), up to {Day}.", added.Count, added[^1].Day);
        }

        return added;
    }
}
