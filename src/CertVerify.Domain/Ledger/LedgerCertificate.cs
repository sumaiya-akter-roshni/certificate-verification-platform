using CertVerify.Domain.Certificates;

namespace CertVerify.Domain.Ledger;

/// <summary>The facts of a certificate that its ledger entries must agree with.</summary>
/// <param name="RevocationHash">Hash of its revocation row; null when there is none.</param>
public sealed record LedgerCertificate(Guid Id, string? CertificateNo, byte[]? CanonicalHash, CertificateStatus Status, byte[]? RevocationHash = null)
{
    public static LedgerCertificate From(Certificate certificate, Revocation? revocation)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        return new(certificate.Id, certificate.CertificateNo, certificate.CanonicalHash, certificate.Status, revocation is null ? null : LedgerChain.RevocationHash(revocation));
    }

    /// <summary>True when this one entry is about this certificate and says the same as the certificate does now.</summary>
    public bool AgreesWith(LedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.CertificateId == Id
            && entry.CertificateNo == CertificateNo
            && entry.EventType switch
            {
                LedgerEventType.Issued => Same(entry.PayloadHash, CanonicalHash),
                LedgerEventType.Revoked => Status == CertificateStatus.Revoked && Same(entry.PayloadHash, RevocationHash),
                _ => false,
            };
    }

    /// <summary>
    /// True when <paramref name="entries"/>, all ledger entries of this certificate, are unchanged and tell its whole story:
    /// issued once, and revoked exactly when its status says so.
    /// </summary>
    public bool AgreesWith(IReadOnlyCollection<LedgerEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        LedgerEventType[] expected = Status == CertificateStatus.Revoked ? [LedgerEventType.Issued, LedgerEventType.Revoked] : [LedgerEventType.Issued];
        return entries.OrderBy(e => e.Sequence).Select(e => e.EventType).SequenceEqual(expected)
            && entries.All(e => IsIntact(e) && AgreesWith(e));
    }

    /// <summary>True when the entry's own hash fits its other columns.</summary>
    internal static bool IsIntact(LedgerEntry entry) =>
        entry.PayloadHash.Length == LedgerChain.HashLength
        && entry.PreviousHash.Length == LedgerChain.HashLength
        && Same(entry.EntryHash, LedgerChain.EntryHash(entry));

    internal static bool Same(byte[] a, byte[]? b) => b is not null && a.AsSpan().SequenceEqual(b);
}
