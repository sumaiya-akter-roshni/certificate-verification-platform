namespace CertVerify.Domain.Signing;

/// <summary>
/// A public key of the Board. The private key is never stored in the database:
/// <see cref="KeyVaultKeyRef"/> only says where it lives.
/// </summary>
public class SigningKey
{
    public Guid Id { get; set; }

    /// <summary>Key ID written in the QR, for example deb-2026-01.</summary>
    public required string Kid { get; set; }
    public string Algorithm { get; set; } = "ES256";
    public required string PublicKeyPem { get; set; }
    public required string KeyVaultKeyRef { get; set; }
    public SigningKeyStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RetiredAt { get; set; }
}
