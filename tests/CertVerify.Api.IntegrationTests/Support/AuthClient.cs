using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>Calls the auth endpoints the way the admin portal does, handling the refresh cookie by hand.</summary>
public static class AuthClient
{
    public const string CookieName = "__Host-refreshToken";

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    public static async Task<string> ChallengeTokenAsync(this HttpClient client, TestUser user)
    {
        var response = await client.LoginAsync(user.Email, ApiFactory.Password);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeToken").GetString()!;
    }

    public static async Task<HttpResponseMessage> VerifyAsync(this HttpClient client, string challengeToken, string code) =>
        await client.PostAsJsonAsync("/api/v1/auth/2fa", new { challengeToken, code });

    /// <summary>Full login. Returns the access token and the refresh token from the cookie.</summary>
    public static async Task<(string AccessToken, string RefreshToken)> SignInAsync(this HttpClient client, TestUser user)
    {
        var response = await client.VerifyAsync(await client.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!));
        response.EnsureSuccessStatusCode();
        return (await AccessTokenAsync(response), RefreshTokenFrom(response)!);
    }

    public static Task<HttpResponseMessage> RefreshAsync(this HttpClient client, string refreshToken, params (string Name, string Value)[] headers) =>
        client.SendAsync(WithCookie(HttpMethod.Post, "/api/v1/auth/refresh", refreshToken, headers));

    public static Task<HttpResponseMessage> LogoutAsync(this HttpClient client, string refreshToken, params (string Name, string Value)[] headers) =>
        client.SendAsync(WithCookie(HttpMethod.Post, "/api/v1/auth/logout", refreshToken, headers));

    public static Task<HttpResponseMessage> MeAsync(this HttpClient client, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.SendAsync(request);
    }

    public static async Task<string> AccessTokenAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;

    public static async Task<string?> ProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString();

    public static string? RefreshCookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(CookieName + "=", StringComparison.Ordinal))
            : null;

    public static string? RefreshTokenFrom(HttpResponseMessage response)
    {
        var header = RefreshCookieHeader(response);
        return header?[(CookieName.Length + 1)..].Split(';')[0];
    }

    private static HttpRequestMessage WithCookie(HttpMethod method, string path, string refreshToken, (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Cookie", $"{CookieName}={refreshToken}");
        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }
        return request;
    }
}
