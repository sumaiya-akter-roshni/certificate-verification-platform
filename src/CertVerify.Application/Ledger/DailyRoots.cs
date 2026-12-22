using CertVerify.Application.Common;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

/// <summary>What a daily root is made of: one ledger entry, without the rest of its columns.</summary>
public sealed record LedgerLeaf(long Sequence, byte[] EntryHash, DateTimeOffset CreatedAt);

/// <summary>
/// S14, FR-LED-04: the Merkle root of each finished day in Bangladesh. A root is published once and never changes,
/// so a day is only taken when a healthy check has seen all of it.
/// </summary>
public static class DailyRoots
{
    /// <summary>An approval that started just before midnight may be saved just after it. The check must come later.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMinutes(10);

    /// <param name="leaves">The entries after <paramref name="publishedUpTo"/>, in order of their number.</param>
    /// <param name="publishedUpTo">The last entry that already has a root; 0 when there is none.</param>
    /// <param name="checkedUpTo">The last entry of the healthy check.</param>
    /// <param name="checkedAt">When that check began.</param>
    /// <exception cref="InvalidOperationException">An entry is missing, or the days are not in order.</exception>
    public static IReadOnlyList<DailyMerkleRoot> Build(
        IReadOnlyList<LedgerLeaf> leaves, long publishedUpTo, long checkedUpTo, DateTimeOffset checkedAt, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(leaves);
        var roots = new List<DailyMerkleRoot>();
        var expected = publishedUpTo + 1;
        foreach (var day in DaysOf(leaves))
        {
            if (day.Leaves.Any(leaf => leaf.Sequence != expected++))
            {
                throw new InvalidOperationException($"The ledger has no entry {expected - 1}, so no root can be published.");
            }

            var isSeenWhole = BoardCalendar.StartOf(day.Day.AddDays(1)) + SettleTime <= checkedAt && day.Leaves[^1].Sequence <= checkedUpTo;
            if (!isSeenWhole)
            {
                break; // the later days are not finished either
            }

            roots.Add(new DailyMerkleRoot
            {
                Day = day.Day,
                RootHash = MerkleRootCalculator.Calculate(day.Leaves.Select(leaf => leaf.EntryHash)),
                FirstSequence = day.Leaves[0].Sequence,
                LastSequence = day.Leaves[^1].Sequence,
                EntryCount = day.Leaves.Count,
                CreatedAt = createdAt,
            });
        }

        return roots;
    }

    private sealed record LedgerDay(DateOnly Day, List<LedgerLeaf> Leaves);

    private static List<LedgerDay> DaysOf(IEnumerable<LedgerLeaf> leaves)
    {
        var days = new List<LedgerDay>();
        foreach (var leaf in leaves)
        {
            var day = BoardCalendar.Today(leaf.CreatedAt);
            if (days.Count > 0 && days[^1].Day == day)
            {
                days[^1].Leaves.Add(leaf);
            }
            else if (days.Count > 0 && days[^1].Day > day)
            {
                throw new InvalidOperationException($"Ledger entry {leaf.Sequence} is older than the entry before it.");
            }
            else
            {
                days.Add(new LedgerDay(day, [leaf]));
            }
        }

        return days;
    }
}
