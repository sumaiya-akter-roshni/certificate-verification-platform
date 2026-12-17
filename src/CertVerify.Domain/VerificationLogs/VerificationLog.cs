namespace CertVerify.Domain.VerificationLogs;

/// <summary>One public verification attempt. Stores a salted hash of the IP, never the IP itself.</summary>
public class VerificationLog
{
    public long Id { get; init; }

    /// <summary>Null when no certificate matched.</summary>
    public Guid? CertificateId { get; init; }
    public VerificationChannel Channel { get; init; }
    public VerificationMethod Method { get; init; }
    public VerificationResult Result { get; init; }
    public byte[]? IpHash { get; init; }
    public DateTimeOffset VerifiedAt { get; init; }
}
