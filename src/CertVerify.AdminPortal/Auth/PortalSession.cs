using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CertVerify.AdminPortal.Auth;

/// <summary>
/// The portal's own login cookie. It holds the API tokens encrypted inside it,
/// so the browser never sees them and scripts cannot read them.
/// </summary>
public static class PortalSession
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string AccessToken = "access_token";
    private const string RefreshToken = "refresh_token";
    private const string ExpiresAt = "expires_at";

    /// <summary>Signs the staff member in to the portal. Returns false if the API does not know them.</summary>
    public static async Task<bool> SignInAsync(HttpContext http, AuthApi api, SessionTokens tokens)
    {
        var profile = await api.GetProfileAsync(tokens.AccessToken, http.RequestAborted);
        if (profile is null)
        {
            return false;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, profile.Id.ToString()),
            new(ClaimTypes.Name, profile.FullName),
            new(ClaimTypes.Email, profile.Email),
        };
        claims.AddRange(profile.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var properties = new AuthenticationProperties { IsPersistent = false };
        Store(properties, tokens);
        await http.SignInAsync(Scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme)), properties);
        return true;
    }

    public static void Store(AuthenticationProperties properties, SessionTokens tokens)
    {
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = AccessToken, Value = tokens.AccessToken },
            new AuthenticationToken { Name = RefreshToken, Value = tokens.RefreshToken },
            new AuthenticationToken { Name = ExpiresAt, Value = tokens.AccessTokenExpiresAt.ToString("o", CultureInfo.InvariantCulture) },
        ]);
        properties.ExpiresUtc = tokens.RefreshTokenExpiresAt;
    }

    public static string? GetRefreshToken(AuthenticationProperties properties) => properties.GetTokenValue(RefreshToken);

    public static string? GetAccessToken(AuthenticationProperties properties) => properties.GetTokenValue(AccessToken);

    public static DateTimeOffset? GetAccessTokenExpiry(AuthenticationProperties properties) =>
        DateTimeOffset.TryParse(properties.GetTokenValue(ExpiresAt), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
            ? at
            : null;
}
