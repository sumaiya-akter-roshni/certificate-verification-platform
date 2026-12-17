namespace CertVerify.Domain.Ledger;

/// <summary>The Merkle root of one day's ledger entries (table MERKLE_ROOT in the ERD).</summary>
public class DailyMerkleRoot
{
    public DateOnly Day { get; init; }
    public required byte[] RootHash { get; init; }
    public long FirstSequence { get; init; }
    public long LastSequence { get; init; }
    public int EntryCount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
