using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CertVerify.Infrastructure.Identity;

/// <summary>Creates and reads the signed tokens used during login.</summary>
internal sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public const string ChallengePurpose = "2fa-challenge";
    public const string SetupPurpose = "2fa-setup";
    public const string InvitePurpose = "invite";

    private const string PurposeClaim = "purpose";
    private const string PasswordClaim = "pwd";

    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var expiresAt = clock.GetUtcNow().AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(AccessTokenValidation.StampClaim, user.SecurityStamp ?? ""),
        };
        claims.AddRange(roles.Select(role => new Claim(AccessTokenValidation.RoleClaim, role)));

        return (Create(claims, _options.Audience, expiresAt), expiresAt);
    }

    /// <summary>
    /// A token for one step: the login after the password, or the invitation. It has its own audience, so it is never
    /// accepted as an access token.
    /// </summary>
    public string CreateStepToken(ApplicationUser user, string purpose, TimeSpan? lifetime = null)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(PurposeClaim, purpose),
            new Claim(AccessTokenValidation.StampClaim, user.SecurityStamp ?? ""),
            new Claim(PasswordClaim, PasswordMark(user)),
        };
        return Create(claims, StepAudience(purpose), clock.GetUtcNow() + (lifetime ?? StepTokenLifetime));
    }

    public TimeSpan StepTokenLifetime => TimeSpan.FromMinutes(_options.StepTokenMinutes);

    /// <summary>
    /// A step token ends when the password is set, changed or removed. The security stamp alone does not say that:
    /// setting up 2FA also changes it, in the middle of the login.
    /// </summary>
    public static string PasswordMark(ApplicationUser user) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(user.PasswordHash ?? "")));

    /// <summary>Returns what the token says about the user, or null if the token is wrong, expired or for another purpose.</summary>
    public async Task<(Guid UserId, string Stamp, string PasswordMark)?> ReadStepTokenAsync(string token, string purpose)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var result = await _handler.ValidateTokenAsync(token, Parameters(StepAudience(purpose)));
        if (!result.IsValid
            || ClaimValue(result, PurposeClaim) != purpose
            || !Guid.TryParse(ClaimValue(result, JwtRegisteredClaimNames.Sub), out var userId))
        {
            return null;
        }

        return (userId, ClaimValue(result, AccessTokenValidation.StampClaim) ?? "", ClaimValue(result, PasswordClaim) ?? "");
    }

    public static (string Token, byte[] Hash) NewRefreshToken()
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return (token, HashRefreshToken(token));
    }

    public static byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private string Create(IEnumerable<Claim> claims, string audience, DateTimeOffset expiresAt)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return _handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _options.Issuer,
            Audience = audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(AccessTokenValidation.SigningKey(_options), SecurityAlgorithms.HmacSha256),
        });
    }

    private TokenValidationParameters Parameters(string audience)
    {
        var parameters = AccessTokenValidation.Parameters(_options);
        parameters.ValidAudience = audience;
        parameters.LifetimeValidator = (notBefore, expires, _, _) =>
            expires is not null && expires.Value > clock.GetUtcNow().UtcDateTime;
        return parameters;
    }

    private static string? ClaimValue(TokenValidationResult result, string name) =>
        result.Claims.TryGetValue(name, out var value) ? value as string : null;

    private string StepAudience(string purpose) => $"{_options.Audience}:{purpose}";
}
