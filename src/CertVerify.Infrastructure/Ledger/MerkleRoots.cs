using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Ledger;

internal sealed class MerkleRoots(CertVerifyDbContext db, TimeProvider clock) : IMerkleRoots
{
    public async Task<long> PublishedUpToAsync(CancellationToken cancellationToken = default) =>
        await db.MerkleRoots.MaxAsync(r => (long?)r.LastSequence, cancellationToken) ?? 0;

    public async Task<IReadOnlyList<LedgerLeaf>> ReadLeavesAsync(long after, long upTo, CancellationToken cancellationToken = default) =>
        await db.LedgerEntries.AsNoTracking()
            .Where(e => e.Sequence > after && e.Sequence <= upTo)
            .OrderBy(e => e.Sequence)
            .Select(e => new LedgerLeaf(e.Sequence, e.EntryHash, e.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task AddAsync(IReadOnlyList<DailyMerkleRoot> roots, CancellationToken cancellationToken = default)
    {
        db.MerkleRoots.AddRange(roots);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The application may add roots, so someone with its database login could add one for a day still to come.</summary>
    public async Task<PagedResult<DailyMerkleRoot>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var today = BoardCalendar.Today(clock.GetUtcNow());
        var published = db.MerkleRoots.AsNoTracking().Where(r => r.Day <= today);
        var items = await published.OrderByDescending(r => r.Day).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<DailyMerkleRoot>(items, page, pageSize, await published.CountAsync(cancellationToken));
    }
}
