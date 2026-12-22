using CertVerify.Application.Common;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

/// <summary>The published daily roots (table MerkleRoots, append-only).</summary>
public interface IMerkleRoots
{
    /// <summary>The last entry that has a root; 0 when no root was published yet.</summary>
    Task<long> PublishedUpToAsync(CancellationToken cancellationToken = default);

    /// <summary>The entries after <paramref name="after"/> up to <paramref name="upTo"/>, in order.</summary>
    Task<IReadOnlyList<LedgerLeaf>> ReadLeavesAsync(long after, long upTo, CancellationToken cancellationToken = default);

    Task AddAsync(IReadOnlyList<DailyMerkleRoot> roots, CancellationToken cancellationToken = default);

    /// <summary>Newest day first.</summary>
    Task<PagedResult<DailyMerkleRoot>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
