namespace CertVerify.Infrastructure.Signing;

/// <summary>
/// The Board's signing key, until Key Vault is set up at deployment. <see cref="PrivateKeyPem"/> is a secret:
/// user-secrets or an environment variable, never appsettings. In Development, if it is empty, a key is
/// created once in the user's profile folder.
/// </summary>
public sealed class SigningOptions
{
    public const string SectionName = "Signing";

    /// <summary>The key ID in each JWS, for example deb-2026-01. Empty: made from the public key.</summary>
    public string? Kid { get; set; }

    /// <summary>ECDSA P-256 private key, PKCS#8 PEM.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>
    /// Fingerprints (SHA-256 of the public key, hexadecimal) of the Board's older keys whose certificates stay valid.
    /// This server's own key is always trusted. A key that is only in the database is not: whoever can write there
    /// could add their own key and sign certificates with it.
    /// </summary>
    public string[] TrustedFingerprints { get; set; } = [];
}
