using CertVerify.Domain.Certificates;

namespace CertVerify.Domain.Ledger;

/// <summary>The certificate facts the ledger must agree with.</summary>
public sealed record LedgerCertificate(string? CertificateNo, byte[]? CanonicalHash, CertificateStatus Status)
{
    /// <summary>
    /// One entry of this certificate. The event type, certificate and number are not part of the entry's hash,
    /// so they are compared with the certificate instead.
    /// </summary>
    public bool AgreesWith(LedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return CertificateNo == entry.CertificateNo && entry.EventType switch
        {
            LedgerEventType.Issued => CanonicalHash is not null && CanonicalHash.AsSpan().SequenceEqual(entry.PayloadHash),
            LedgerEventType.Revoked => Status == CertificateStatus.Revoked,
            _ => false,
        };
    }

    /// <summary>
    /// All entries of this certificate: issued once, and revoked once if and only if its status is Revoked.
    /// Whether the chain itself is whole is a question for <see cref="LedgerChainVerifier"/>.
    /// </summary>
    public bool AgreesWithAll(IReadOnlyCollection<LedgerEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.All(AgreesWith)
            && entries.Count(e => e.EventType == LedgerEventType.Issued) == 1
            && entries.Count(e => e.EventType == LedgerEventType.Revoked) == (Status == CertificateStatus.Revoked ? 1 : 0);
    }
}
