namespace CertVerify.Domain.Certificates;

/// <summary>Who revoked a certificate, when and why. Cannot be undone.</summary>
public class Revocation
{
    public Guid Id { get; init; }
    public Guid CertificateId { get; init; }
    public required string Reason { get; init; }
    public Guid RevokedById { get; init; }
    public DateTimeOffset RevokedAt { get; init; }
}
