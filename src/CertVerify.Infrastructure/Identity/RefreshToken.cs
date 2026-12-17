using System.Net;

namespace CertVerify.Infrastructure.Identity;

/// <summary>
/// A refresh token for the JWT login. Only the SHA-256 hash is stored, so a leaked
/// database gives no usable tokens. ReplacedByTokenId lets us spot reuse of an old token.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required byte[] TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public IPAddress? CreatedByIp { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }
}
