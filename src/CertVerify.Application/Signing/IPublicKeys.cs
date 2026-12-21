using System.Security.Cryptography;

namespace CertVerify.Application.Signing;

/// <summary>The Board's public keys, by key ID.</summary>
public interface IPublicKeys
{
    /// <summary>
    /// The public key of an Active or Retired key; null when the key ID is unknown, the key is marked Compromised
    /// (its signatures are no longer trusted), or its fingerprint is not named outside the database. The caller disposes the key.
    /// </summary>
    Task<ECDsa?> FindTrustedAsync(string kid, CancellationToken cancellationToken = default);
}
