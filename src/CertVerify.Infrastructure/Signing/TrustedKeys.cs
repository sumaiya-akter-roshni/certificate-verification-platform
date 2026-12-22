using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace CertVerify.Infrastructure.Signing;

/// <summary>
/// The public keys that may prove a certificate: this server's own key and the older ones named in
/// <see cref="SigningOptions.TrustedFingerprints"/>. The list is outside the database on purpose, so someone
/// who can write to the database cannot add a key of their own.
/// </summary>
internal sealed class TrustedKeys(LocalSigningKey localKey, IOptions<SigningOptions> options)
{
    private readonly HashSet<string> _fingerprints =
        new([Fingerprint(localKey.Key), .. options.Value.TrustedFingerprintList()], StringComparer.OrdinalIgnoreCase);

    /// <summary>The key in the PEM text when it is trusted, otherwise null. The caller disposes it.</summary>
    public ECDsa? Import(string publicKeyPem)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(publicKeyPem);
            if (_fingerprints.Contains(Fingerprint(key)))
            {
                return key;
            }
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException)
        {
            // Not a readable key, so not one of ours.
        }

        key.Dispose();
        return null;
    }

    /// <summary>SHA-256 of the public key (DER, SubjectPublicKeyInfo), as openssl shows it.</summary>
    internal static string Fingerprint(ECDsa key) => Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));
}
