using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CertVerify.Infrastructure.Identity;

/// <summary>How an access token is checked. The API's JWT bearer setup uses these rules.</summary>
public static class AccessTokenValidation
{
    public const string RoleClaim = "role";

    /// <summary>Changes with the password or the 2FA key, so every token from before stops working.</summary>
    public const string StampClaim = "stamp";

    public static TokenValidationParameters Parameters(JwtOptions options) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Audience,
        IssuerSigningKey = SigningKey(options),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = JwtRegisteredClaimNames.Name,
        RoleClaimType = RoleClaim,
        ClockSkew = TimeSpan.FromSeconds(30),
    };

    internal static SymmetricSecurityKey SigningKey(JwtOptions options) => new(Encoding.UTF8.GetBytes(options.SigningKey));
}
