using CertVerify.Domain.Signing;

namespace CertVerify.Application.Signing;

/// <summary>The key this server signs with: its key ID and the SHA-256 fingerprint of its public key.</summary>
public sealed record ServerSigningKey(string Kid, string Fingerprint);

/// <param name="IsTrusted">
/// This server would accept the key's certificates: it is not Compromised and its fingerprint is this server's own or
/// is named in the settings. When false, every certificate the key signed shows Tampered.
/// </param>
public sealed record SigningKeySummary(
    string Kid, string Algorithm, SigningKeyStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? RetiredAt, int CertificatesSigned, bool IsTrusted);

/// <param name="Keys">Newest first.</param>
/// <param name="ServerKeyStatus">The status of <paramref name="ServerKey"/> in SigningKeys; null while it is not there yet.</param>
public sealed record SigningKeyList(IReadOnlyList<SigningKeySummary> Keys, ServerSigningKey ServerKey, SigningKeyStatus? ServerKeyStatus);

/// <summary>
/// The signing keys for the Super Admin (US-25). The private key never leaves the place that holds it; a rotation can
/// only make the key this server already holds the active one.
/// </summary>
public interface ISigningKeys
{
    ServerSigningKey ServerKey { get; }

    Task<SigningKeyList> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Every key, tracked and locked until the transaction ends, so two rotations run one after the other.</summary>
    Task<IReadOnlyList<SigningKey>> FindForRotationAsync(CancellationToken cancellationToken = default);

    /// <summary>Whether this server accepts the key's certificates (see <see cref="SigningKeySummary.IsTrusted"/>).</summary>
    bool IsTrusted(SigningKey key);

    /// <summary>Adds this server's key as the active key, saved with the next save.</summary>
    SigningKey AddServerKey(DateTimeOffset now);

    Task SaveAsync(CancellationToken cancellationToken = default);
}
