namespace CertVerify.Domain.Ledger;

/// <summary>
/// One event in the append-only hash chain. <see cref="LedgerChain"/> makes entries and says what EntryHash covers.
/// The database refuses updates and deletes.
/// </summary>
public class LedgerEntry
{
    /// <summary>1, 2, 3 ... with no gaps. Assigned by the ledger service, not by the database.</summary>
    public long Sequence { get; init; }
    public LedgerEventType EventType { get; init; }
    public Guid CertificateId { get; init; }
    public required string CertificateNo { get; init; }
    public required byte[] PayloadHash { get; init; }
    public required byte[] PreviousHash { get; init; }
    public required byte[] EntryHash { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
