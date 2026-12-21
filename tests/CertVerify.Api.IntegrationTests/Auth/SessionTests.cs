using System.Net;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>US-02: silent refresh, single-use refresh tokens, logout.</summary>
public class SessionTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Refresh_gives_new_tokens_and_the_old_refresh_token_stops_working()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, firstRefresh) = await client.SignInAsync(user);

        var refreshed = await client.RefreshAsync(firstRefresh);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var secondRefresh = AuthClient.RefreshTokenFrom(refreshed)!;
        Assert.NotEqual(firstRefresh, secondRefresh);
        Assert.Equal(HttpStatusCode.OK, (await client.MeAsync(await AuthClient.AccessTokenAsync(refreshed))).StatusCode);

        await ReplacedLongAgoAsync(user);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(firstRefresh)).StatusCode);
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_ends_the_newer_session_too()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, stolen) = await client.SignInAsync(user);
        var current = AuthClient.RefreshTokenFrom(await client.RefreshAsync(stolen))!;
        await ReplacedLongAgoAsync(user);

        await client.RefreshAsync(stolen);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(current)).StatusCode);
    }

    [Fact]
    public async Task The_same_token_again_at_once_is_a_reload_and_ends_nothing()
    {
        // A reload while the first answer is still on its way, often while the server wakes up, sends the old cookie again.
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, first) = await client.SignInAsync(user);
        Assert.Equal(HttpStatusCode.OK, (await client.RefreshAsync(first)).StatusCode);

        var again = await client.RefreshAsync(first);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.RefreshAsync(AuthClient.RefreshTokenFrom(again)!)).StatusCode);
        Assert.False(await api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == AuditActions.RefreshTokenReused && a.EntityId == user.Id.ToString())));
    }

    [Fact]
    public async Task Two_calls_with_the_same_token_at_the_same_moment_both_get_tokens()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, refresh) = await client.SignInAsync(user);

        var answers = await Task.WhenAll(client.RefreshAsync(refresh), client.RefreshAsync(refresh));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(1, await ActiveTokensAsync(user)); // one session, not two
    }

    [Fact]
    public async Task Three_calls_with_the_same_token_at_the_same_moment_all_get_tokens()
    {
        // A double reload while the first answer is on its way.
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, refresh) = await client.SignInAsync(user);

        var answers = await Task.WhenAll(client.RefreshAsync(refresh), client.RefreshAsync(refresh), client.RefreshAsync(refresh));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(1, await ActiveTokensAsync(user));
    }

    [Fact]
    public async Task An_old_token_soon_after_signing_out_ends_no_other_session()
    {
        // Signed out in one tab; another tab still had the cookie from before the last renewal.
        var user = await api.CreateUserAsync();
        // A code works once, so the phone signs in first with the code of the last 30 seconds.
        var phone = await PhoneSessionAsync(user);
        var laptop = api.CreateHttpsClient();
        var (_, old) = await laptop.SignInAsync(user);
        var current = AuthClient.RefreshTokenFrom(await laptop.RefreshAsync(old))!;
        await laptop.LogoutAsync(current);

        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.RefreshAsync(old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.CreateHttpsClient().RefreshAsync(phone)).StatusCode);
    }

    [Fact]
    public async Task A_copy_after_the_grace_time_ends_every_session_even_after_more_renewals()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, stolen) = await client.SignInAsync(user);
        var second = AuthClient.RefreshTokenFrom(await client.RefreshAsync(stolen))!;
        await ReplacedLongAgoAsync(user);
        var third = AuthClient.RefreshTokenFrom(await client.RefreshAsync(second))!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(stolen)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(third)).StatusCode);
        Assert.Equal(0, await ActiveTokensAsync(user));
        Assert.True(await api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == AuditActions.RefreshTokenReused && a.EntityId == user.Id.ToString())));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var (_, refresh) = await client.SignInAsync(user);

        var logout = await client.LogoutAsync(refresh);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains(AuthClient.CookieName + "=;", AuthClient.RefreshCookieHeader(logout));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(refresh)).StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_is_refused()
    {
        var response = await api.CreateHttpsClient().PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Sec-Fetch-Site", "same-site")]
    [InlineData("Origin", "https://evil.example")]
    [InlineData("Origin", "null")]
    public async Task Another_site_cannot_use_the_session(string header, string value)
    {
        var client = api.CreateHttpsClient();
        var (_, refresh) = await client.SignInAsync(await api.CreateUserAsync());

        var refreshed = await client.RefreshAsync(refresh, (header, value));
        var loggedOut = await client.LogoutAsync(refresh, (header, value));

        Assert.Equal(HttpStatusCode.Forbidden, refreshed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, loggedOut.StatusCode);
        // Refused before the token was used, so the staff member's own session goes on.
        Assert.Equal(HttpStatusCode.OK, (await client.RefreshAsync(refresh)).StatusCode);
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "same-origin")]
    [InlineData("Origin", "https://localhost")]
    [InlineData("Origin", "https://verify.example")] // the public address, when another server passes the calls on
    public async Task Our_own_pages_can_renew_the_session(string header, string value)
    {
        var client = api.CreateHttpsClient();
        var (_, refresh) = await client.SignInAsync(await api.CreateUserAsync());

        Assert.Equal(HttpStatusCode.OK, (await client.RefreshAsync(refresh, (header, value))).StatusCode);
    }

    [Fact]
    public async Task Refresh_and_logout_have_their_own_limit()
    {
        using var limited = api.WithWebHostBuilder(web => web.UseSetting("RateLimits:SessionPerMinute", "2"));
        var client = api.CreateHttpsClient(limited);

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 2; i++)
        {
            answers.Add((await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
        }
        answers.Add((await client.PostAsync("/api/v1/auth/logout", null)).StatusCode);

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], answers);
    }

    private async Task<string> PhoneSessionAsync(TestUser user)
    {
        var phone = api.CreateHttpsClient();
        var signedIn = await phone.VerifyAsync(await phone.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!, DateTimeOffset.UtcNow.AddSeconds(-30)));
        signedIn.EnsureSuccessStatusCode();
        return AuthClient.RefreshTokenFrom(signedIn)!;
    }

    private Task<int> ActiveTokensAsync(TestUser user) =>
        api.QueryAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == user.Id && t.RevokedAt == null));

    /// <summary>Makes every replaced token of the person look as if it was replaced a minute ago, after the grace time.</summary>
    private Task ReplacedLongAgoAsync(TestUser user) => api.QueryAsync(db => db.RefreshTokens
        .Where(t => t.UserId == user.Id && t.RevokedAt != null)
        .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow.AddMinutes(-1))));
}
