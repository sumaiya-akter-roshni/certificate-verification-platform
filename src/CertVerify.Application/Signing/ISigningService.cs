namespace CertVerify.Application.Signing;

/// <summary>The key new certificates are signed with: its row in SigningKeys and the kid written in the JWS.</summary>
public sealed record ActiveSigningKey(Guid Id, string Kid);

/// <summary>Signs with the Board's private key, which never leaves the signer (Key Vault in production).</summary>
public interface ISigningService
{
    /// <exception cref="SigningUnavailableException">No active key, or the signer does not answer.</exception>
    Task<ActiveSigningKey> GetActiveKeyAsync(CancellationToken cancellationToken = default);

    /// <summary>Signs a SHA-256 digest with ES256; returns the 64-byte R‖S signature.</summary>
    /// <exception cref="SigningUnavailableException">The signer does not answer.</exception>
    Task<byte[]> SignDigestAsync(ActiveSigningKey key, byte[] digest, CancellationToken cancellationToken = default);
}

public sealed class SigningUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
