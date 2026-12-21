using System.Security.Cryptography;

namespace CertVerify.Application.Signing;

/// <summary>One public key: the point (X, Y) on the curve P-256.</summary>
public sealed record TrustedKey(string Kid, byte[] X, byte[] Y);

/// <summary>The Board's public keys, by key ID.</summary>
public interface IPublicKeys
{
    /// <summary>
    /// The public key of an Active or Retired key; null when the key ID is unknown, the key is marked
    /// Compromised, or the key is not on the list of trusted keys kept outside the database. The caller disposes the key.
    /// </summary>
    Task<ECDsa?> FindTrustedAsync(string kid, CancellationToken cancellationToken = default);

    /// <summary>All keys that <see cref="FindTrustedAsync"/> would give, by key ID.</summary>
    Task<IReadOnlyList<TrustedKey>> ListTrustedAsync(CancellationToken cancellationToken = default);
}
