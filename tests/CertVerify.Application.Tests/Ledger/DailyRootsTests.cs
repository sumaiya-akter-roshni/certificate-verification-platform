using System.Security.Cryptography;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Tests.Ledger;

/// <summary>S14, FR-LED-04: one Merkle root for each finished day in Bangladesh, only of entries a healthy check has seen.</summary>
public class DailyRootsTests
{
    // 22 December 2026 begins in Dhaka at 18:00 UTC on 21 December.
    private static readonly DateOnly Day21 = new(2026, 12, 21);
    private static readonly DateOnly Day22 = new(2026, 12, 22);
    private static DateTimeOffset Dhaka(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(6));

    private static LedgerLeaf Leaf(long sequence, DateTimeOffset createdAt) => new(sequence, SHA256.HashData(BitConverter.GetBytes(sequence)), createdAt);

    [Fact]
    public void Each_finished_day_gets_the_root_of_its_own_entries_in_order()
    {
        LedgerLeaf[] leaves = [Leaf(1, Dhaka(21, 9)), Leaf(2, Dhaka(21, 23, 59)), Leaf(3, Dhaka(22, 0, 1))];

        var roots = DailyRoots.Build(leaves, publishedUpTo: 0, checkedUpTo: 3, checkedAt: Dhaka(23, 2), createdAt: Dhaka(23, 2));

        Assert.Collection(
            roots,
            r =>
            {
                Assert.Equal(Day21, r.Day);
                Assert.Equal((1, 2, 2), (r.FirstSequence, r.LastSequence, r.EntryCount));
                Assert.Equal(MerkleRootCalculator.Calculate([leaves[0].EntryHash, leaves[1].EntryHash]), r.RootHash);
            },
            r =>
            {
                Assert.Equal(Day22, r.Day);
                Assert.Equal((3, 3, 1), (r.FirstSequence, r.LastSequence, r.EntryCount));
                Assert.Equal(leaves[2].EntryHash, r.RootHash);
            });
        Assert.All(roots, r => Assert.Equal(Dhaka(23, 2), r.CreatedAt));
    }

    [Fact]
    public void Today_is_not_finished_so_it_waits_for_tomorrow()
    {
        var roots = DailyRoots.Build([Leaf(1, Dhaka(21, 9)), Leaf(2, Dhaka(22, 1))], 0, 2, checkedAt: Dhaka(22, 2), createdAt: Dhaka(22, 2));

        Assert.Equal([Day21], roots.Select(r => r.Day));
    }

    /// <summary>An approval that started at 23:59 may be saved a moment after midnight. The check must come after that.</summary>
    [Fact]
    public void A_check_just_after_midnight_is_too_early_for_the_day_before()
    {
        Assert.Empty(DailyRoots.Build([Leaf(1, Dhaka(21, 23, 59))], 0, 1, checkedAt: Dhaka(22, 0, 2), createdAt: Dhaka(22, 0, 2)));
        Assert.Single(DailyRoots.Build([Leaf(1, Dhaka(21, 23, 59))], 0, 1, checkedAt: Dhaka(22, 0, 30), createdAt: Dhaka(22, 0, 30)));
    }

    [Fact]
    public void A_day_with_entries_the_check_has_not_seen_is_not_published()
    {
        var roots = DailyRoots.Build([Leaf(1, Dhaka(21, 9)), Leaf(2, Dhaka(22, 9)), Leaf(3, Dhaka(22, 10))], 0, checkedUpTo: 2, checkedAt: Dhaka(23, 2), createdAt: Dhaka(23, 2));

        Assert.Equal([Day21], roots.Select(r => r.Day));
    }

    [Fact]
    public void Days_already_published_are_not_published_again()
    {
        var roots = DailyRoots.Build([Leaf(3, Dhaka(22, 9))], publishedUpTo: 2, checkedUpTo: 3, checkedAt: Dhaka(23, 2), createdAt: Dhaka(23, 2));

        Assert.Equal((3, 3), (roots.Single().FirstSequence, roots.Single().LastSequence));
    }

    [Fact]
    public void Nothing_new_gives_nothing()
    {
        Assert.Empty(DailyRoots.Build([], publishedUpTo: 5, checkedUpTo: 5, checkedAt: Dhaka(23, 2), createdAt: Dhaka(23, 2)));
    }

    [Theory]
    [InlineData(2L)] // the first entry after the published ones is missing
    [InlineData(4L)] // a gap in the middle
    public void Missing_entries_stop_the_publication(long missing)
    {
        var leaves = new[] { 2L, 3L, 4L, 5L }.Where(s => s != missing).Select(s => Leaf(s, Dhaka(21, 9))).ToList();

        Assert.Throws<InvalidOperationException>(() => DailyRoots.Build(leaves, 1, 5, Dhaka(23, 2), Dhaka(23, 2)));
    }

    /// <summary>The ledger is written in time order. If a day comes back, a clock was wrong, and the roots would not mean one day.</summary>
    [Fact]
    public void Entries_out_of_time_order_stop_the_publication()
    {
        LedgerLeaf[] leaves = [Leaf(1, Dhaka(22, 9)), Leaf(2, Dhaka(21, 9))];

        Assert.Throws<InvalidOperationException>(() => DailyRoots.Build(leaves, 0, 2, Dhaka(23, 2), Dhaka(23, 2)));
    }
}
