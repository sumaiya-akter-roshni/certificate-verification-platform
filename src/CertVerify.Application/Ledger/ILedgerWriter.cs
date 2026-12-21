using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Ledger;

/// <summary>
/// Appends events to the hash-chained ledger (FR-LED-01). Used by approve and revoke.
/// Call it inside a transaction: the entry is saved with the next save, and appends are serialized
/// so two events can never take the same sequence number.
/// </summary>
public interface ILedgerWriter
{
    /// <exception cref="LedgerBusyException">Other appends took too long; nothing was saved.</exception>
    Task<LedgerEntry> AppendAsync(LedgerEventType eventType, Guid certificateId, string certificateNo, byte[] payloadHash, CancellationToken cancellationToken = default);
}
