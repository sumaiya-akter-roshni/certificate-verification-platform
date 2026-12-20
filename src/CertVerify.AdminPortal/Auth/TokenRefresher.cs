using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace CertVerify.AdminPortal.Auth;

/// <summary>
/// Silent refresh (US-02): before the 15-minute access token runs out, swap the refresh token
/// for new ones. A browser loads several files at once; the lock and the short cache make sure
/// the single-use refresh token is sent to the API only once.
/// </summary>
public sealed class TokenRefresher(IHttpClientFactory clients, IMemoryCache cache, TimeProvider clock)
{
    private static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RememberResult = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _lock = new(1, 1);

    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var refresher = context.HttpContext.RequestServices.GetRequiredService<TokenRefresher>();
        await refresher.RefreshIfNeededAsync(context);
    }

    private async Task RefreshIfNeededAsync(CookieValidatePrincipalContext context)
    {
        var expiresAt = PortalSession.GetAccessTokenExpiry(context.Properties);
        if (expiresAt is not null && expiresAt.Value - clock.GetUtcNow() > RefreshBefore)
        {
            return;
        }

        var refreshToken = PortalSession.GetRefreshToken(context.Properties);
        var result = string.IsNullOrEmpty(refreshToken)
            ? TokenResult.Failed("No refresh token.", startOver: true)
            : await RefreshOnceAsync(refreshToken, context.HttpContext.RequestAborted);
        if (result.Tokens is null)
        {
            // Only a refused token ends the session. If the API is busy (429, 5xx), the next request tries again.
            if (!result.StartOver)
            {
                return;
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(PortalSession.Scheme);
            return;
        }

        PortalSession.Store(context.Properties, result.Tokens);
        context.ShouldRenew = true;
    }

    private async Task<TokenResult> RefreshOnceAsync(string refreshToken, CancellationToken ct)
    {
        var key = "refresh:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
        if (cache.TryGetValue(key, out TokenResult? known))
        {
            return known!;
        }

        await _lock.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(key, out known))
            {
                return known!;
            }

            var result = await new AuthApi(clients.CreateClient(AuthApi.ClientName)).RefreshAsync(refreshToken, ct);
            if (result.Tokens is not null || result.StartOver)
            {
                cache.Set(key, result, RememberResult);
            }
            return result;
        }
        finally
        {
            _lock.Release();
        }
    }
}
