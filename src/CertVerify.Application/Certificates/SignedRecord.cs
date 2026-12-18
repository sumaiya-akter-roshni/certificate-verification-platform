using System.Security.Cryptography;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;

namespace CertVerify.Application.Certificates;

/// <summary>Rebuilds the canonical payload of a signed certificate from its stored record (docs/05_API_Design.md 4.1).</summary>
public static class SignedRecord
{
    /// <summary>The canonical payload bytes, built from the record as it is now. Needs a signed record.</summary>
    public static byte[] Canonical(IssuedRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var c = record.Certificate;
        if (c.CertificateNo is null || c.IssuedAt is null || c.PrivateSalt is null)
        {
            throw new InvalidOperationException($"Certificate {c.Id} is not signed.");
        }

        var issueDate = BoardCalendar.Today(c.IssuedAt.Value);
        return SignedPayload.Build(c, c.CertificateNo, record.Exam.Type, record.Exam.Year, record.Institution.Eiin, issueDate, c.PrivateSalt)
            .ToCanonicalJson();
    }

    /// <summary>True when the rebuilt payload hashes to the hash stored at signing.</summary>
    public static bool MatchesStoredHash(IssuedRecord record, byte[] canonical) =>
        record.Certificate.CanonicalHash is { } stored && CryptographicOperations.FixedTimeEquals(SHA256.HashData(canonical), stored);
}
