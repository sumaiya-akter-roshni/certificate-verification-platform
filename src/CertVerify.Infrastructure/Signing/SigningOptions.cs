namespace CertVerify.Infrastructure.Signing;

/// <summary>
/// The Board's signing key, until Key Vault is set up at deployment. <see cref="PrivateKeyPem"/> is a secret:
/// user-secrets or an environment variable, never appsettings. In Development, if it is empty, a key is
/// created once in the user's profile folder.
/// </summary>
public sealed class SigningOptions
{
    public const string SectionName = "Signing";
    private const int FingerprintLength = 64;

    /// <summary>The key ID in each JWS, for example deb-2026-01. Empty: made from the public key.</summary>
    public string? Kid { get; set; }

    /// <summary>ECDSA P-256 private key, PKCS#8 PEM.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>
    /// Older keys whose certificates stay valid: the SHA-256 fingerprint of each public key, separated by commas.
    /// Needed after a key change only. Take out a key that was stolen.
    /// </summary>
    public string? TrustedFingerprints { get; set; }

    internal IReadOnlyList<string> TrustedFingerprintList() =>
        (TrustedFingerprints ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal bool HasReadableFingerprints() =>
        TrustedFingerprintList().All(f => f.Length == FingerprintLength && f.All(char.IsAsciiHexDigit));
}
