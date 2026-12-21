using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CertVerify.AdminPortal.Auth;

/// <summary>
/// Calls the API's /auth endpoints from the portal server. The HttpClient keeps no cookies
/// (it is shared by every user), so the refresh token is read and sent by hand.
/// </summary>
public sealed class AuthApi(HttpClient http)
{
    public const string ClientName = "CertVerifyApi";
    private const string RefreshCookie = "__Host-refreshToken";
    private const string GenericError = "Something went wrong. Please try again.";
    private const string InvalidCodeType = "https://verify.example/errors/invalid-code";

    public async Task<LoginStep> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/v1/auth/login", new { email, password }, ct);
        if (!response.IsSuccessStatusCode)
        {
            return LoginStep.Failed((await ReadProblemAsync(response, ct)).Message);
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        return body.GetProperty("requiresTwoFactor").GetBoolean()
            ? new LoginStep(LoginStepKind.EnterCode, body.GetProperty("challengeToken").GetString())
            : new LoginStep(LoginStepKind.SetUpAuthenticator, body.GetProperty("setupToken").GetString());
    }

    public Task<TokenResult> VerifyCodeAsync(string challengeToken, string code, CancellationToken ct = default) =>
        PostForTokensAsync("api/v1/auth/2fa", new { challengeToken, code }, ct);

    public async Task<AuthenticatorSetup?> GetAuthenticatorSetupAsync(string setupToken, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/v1/auth/2fa/setup", new { setupToken }, ct);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<AuthenticatorSetup>(ct)
            : null;
    }

    public Task<TokenResult> EnableAuthenticatorAsync(string setupToken, string code, CancellationToken ct = default) =>
        PostForTokensAsync("api/v1/auth/2fa/enable", new { setupToken, code }, ct);

    public async Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        using var request = WithRefreshCookie("api/v1/auth/refresh", refreshToken);
        using var response = await http.SendAsync(request, ct);
        return await ReadTokensAsync(response, ct);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        using var request = WithRefreshCookie("api/v1/auth/logout", refreshToken);
        using var response = await http.SendAsync(request, ct);
    }

    public async Task<StaffProfile?> GetProfileAsync(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<StaffProfile>(ct) : null;
    }

    private async Task<TokenResult> PostForTokensAsync(string path, object body, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(path, body, ct);
        return await ReadTokensAsync(response, ct);
    }

    private static async Task<TokenResult> ReadTokensAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            var problem = await ReadProblemAsync(response, ct);
            var startOver = response.StatusCode == HttpStatusCode.Locked
                || (response.StatusCode == HttpStatusCode.Unauthorized && problem.Type != InvalidCodeType);
            return TokenResult.Failed(problem.Message, startOver);
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var (refreshToken, refreshExpires) = ReadRefreshCookie(response);
        if (refreshToken is null)
        {
            return TokenResult.Failed(GenericError);
        }

        var tokens = new SessionTokens(
            body.GetProperty("accessToken").GetString()!,
            DateTimeOffset.UtcNow.AddSeconds(body.GetProperty("expiresIn").GetInt32()),
            refreshToken,
            refreshExpires ?? DateTimeOffset.UtcNow.AddDays(7));
        return new TokenResult(tokens, null);
    }

    /// <summary>Reads the Problem Details once. The API's titles are written to be shown to the user as they are.</summary>
    private static async Task<(string? Type, string Message)> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return (null, "Too many attempts. Wait a minute and try again.");
        }

        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var type = problem.TryGetProperty("type", out var t) ? t.GetString() : null;
            var title = problem.TryGetProperty("title", out var m) ? m.GetString() : null;
            return (type, title ?? GenericError);
        }
        catch (JsonException)
        {
            return (null, GenericError);
        }
    }

    private static (string? Token, DateTimeOffset? ExpiresAt) ReadRefreshCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            return (null, null);
        }

        var cookie = cookies
            .Select(c => SetCookieHeaderValue(c))
            .FirstOrDefault(c => c is not null && c.Value.Name == RefreshCookie && c.Value.Value.Length > 0);
        return cookie is null ? (null, null) : (cookie.Value.Value, cookie.Value.Expires);
    }

    private static (string Name, string Value, DateTimeOffset? Expires)? SetCookieHeaderValue(string header)
    {
        var parts = header.Split(';', StringSplitOptions.TrimEntries);
        var nameValue = parts[0].Split('=', 2);
        if (nameValue.Length != 2)
        {
            return null;
        }

        var expires = parts
            .Where(p => p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase))
            .Select(p => DateTimeOffset.TryParse(p["expires=".Length..], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var at) ? at : (DateTimeOffset?)null)
            .FirstOrDefault();
        return (nameValue[0], nameValue[1], expires);
    }

    private static HttpRequestMessage WithRefreshCookie(string path, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", $"{RefreshCookie}={refreshToken}");
        return request;
    }
}

public enum LoginStepKind
{
    EnterCode,
    SetUpAuthenticator,
    Failed,
}

public sealed record LoginStep(LoginStepKind Kind, string? Token, string? Error = null)
{
    public static LoginStep Failed(string error) => new(LoginStepKind.Failed, null, error);
}

public sealed record SessionTokens(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

/// <summary><see cref="StartOver"/> means the login must begin again from the password (step token expired or account locked).</summary>
public sealed record TokenResult(SessionTokens? Tokens, string? Error, bool StartOver = false)
{
    public static TokenResult Failed(string error, bool startOver = false) => new(null, error, startOver);
}

public sealed record AuthenticatorSetup(string SharedKey, string AuthenticatorUri);

public sealed record StaffProfile(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles);
