using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>US-02: password, then 2FA code; lockout after 5 failures.</summary>
public class LoginTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string InvalidCredentials = "https://verify.example/errors/invalid-credentials";
    private const string AccountLocked = "https://verify.example/errors/account-locked";

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        var wrongPassword = await client.LoginAsync(user.Email, "Not-The-Password-1");
        var unknownEmail = await client.LoginAsync("nobody@deb.test", "Not-The-Password-1");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(InvalidCredentials, await AuthClient.ProblemTypeAsync(wrongPassword));
        Assert.Equal(InvalidCredentials, await AuthClient.ProblemTypeAsync(unknownEmail));
    }

    [Fact]
    public async Task Correct_password_gives_a_challenge_not_tokens()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        var response = await client.LoginAsync(user.Email, ApiFactory.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("requiresTwoFactor").GetBoolean());
        Assert.Equal(300, body.GetProperty("expiresIn").GetInt32());
        Assert.False(body.TryGetProperty("accessToken", out _));
        Assert.Null(AuthClient.RefreshCookieHeader(response));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync(user.Email, "Wrong-Password-1")).StatusCode);
        }
        var fifth = await client.LoginAsync(user.Email, "Wrong-Password-1");
        var rightPassword = await client.LoginAsync(user.Email, ApiFactory.Password);

        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);
        Assert.Equal(AccountLocked, await AuthClient.ProblemTypeAsync(fifth));
        Assert.Equal(HttpStatusCode.Locked, rightPassword.StatusCode);

        var lockoutEnd = await api.QueryAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync());
        Assert.InRange(lockoutEnd!.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task Wrong_2fa_codes_count_toward_the_lockout()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var challenge = await client.ChallengeTokenAsync(user);

        HttpResponseMessage last = null!;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            last = await client.VerifyAsync(challenge, Totp.WrongCode(user.AuthenticatorKey!));
        }

        Assert.Equal(HttpStatusCode.Locked, last.StatusCode);
        Assert.Equal(HttpStatusCode.Locked, (await client.VerifyAsync(challenge, Totp.Code(user.AuthenticatorKey!))).StatusCode);
    }

    [Fact]
    public async Task Right_code_gives_a_15_minute_access_token_and_a_safe_refresh_cookie()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        var response = await client.VerifyAsync(await client.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.InRange(body.GetProperty("expiresIn").GetInt32(), 898, 900);

        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal(TimeSpan.FromMinutes(15), token.ValidTo - token.IssuedAt);
        Assert.Equal(user.Id.ToString(), token.Subject);

        var cookie = AuthClient.RefreshCookieHeader(response)!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        // "__Host-": the browser takes it only for this exact host, and only with this path, secure and no domain.
        Assert.Contains("path=/;", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    [Fact]
    public async Task Me_returns_the_user_and_roles()
    {
        var user = await api.CreateUserAsync(role: "Approver");
        var client = api.CreateHttpsClient();
        var (accessToken, _) = await client.SignInAsync(user);

        var response = await client.MeAsync(accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(user.Email, body.GetProperty("email").GetString());
        Assert.Equal(["Approver"], body.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Challenge_token_is_not_an_access_token()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        var response = await client.MeAsync(await client.ChallengeTokenAsync(user));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_cannot_log_in()
    {
        var user = await api.CreateUserAsync(active: false);

        var response = await api.CreateHttpsClient().LoginAsync(user.Email, ApiFactory.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_and_failures_are_written_to_the_audit_log()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        await client.LoginAsync(user.Email, "Wrong-Password-1");
        await client.SignInAsync(user);

        var actions = await api.QueryAsync(db => db.AuditLogs
            .Where(a => a.UserId == user.Id)
            .OrderBy(a => a.Id)
            .Select(a => a.Action)
            .ToListAsync());

        Assert.Equal([AuditActions.LoginFailed, AuditActions.Login], actions);
    }

    [Fact]
    public async Task Too_many_login_requests_get_429_with_retry_after()
    {
        var limited = api.WithWebHostBuilder(host => host.UseSetting("RateLimits:LoginPerMinute", "2"));
        var client = api.CreateHttpsClient(limited);

        await client.LoginAsync("a@deb.test", "x");
        await client.LoginAsync("a@deb.test", "x");
        var third = await client.LoginAsync("a@deb.test", "x");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.Contains("Retry-After"));
    }

    /// <summary>Someone who sees or records a code while it is typed must not be able to use it too.</summary>
    [Fact]
    public async Task A_code_works_only_once()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var now = DateTimeOffset.UtcNow;
        var code = Totp.Code(user.AuthenticatorKey!, now);
        Assert.Equal(HttpStatusCode.OK, (await client.VerifyAsync(await client.ChallengeTokenAsync(user), code)).StatusCode);

        var again = await client.VerifyAsync(await client.ChallengeTokenAsync(user), code);
        var older = await client.VerifyAsync(await client.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!, now.AddSeconds(-30)));
        var next = await client.VerifyAsync(await client.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!, now.AddSeconds(30)));

        Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, older.StatusCode);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    [Fact]
    public async Task One_code_sent_many_times_at_once_gives_one_session()
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();
        var challenge = await client.ChallengeTokenAsync(user);
        var code = Totp.Code(user.AuthenticatorKey!);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.VerifyAsync(challenge, code)));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await api.QueryAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == user.Id)));
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(5)]
    public async Task A_code_from_another_time_is_refused(int minutes)
    {
        var user = await api.CreateUserAsync();
        var client = api.CreateHttpsClient();

        var response = await client.VerifyAsync(await client.ChallengeTokenAsync(user), Totp.Code(user.AuthenticatorKey!, DateTimeOffset.UtcNow.AddMinutes(minutes)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>The audit log is kept for good, so a password typed into the wrong box must not get into it.</summary>
    [Fact]
    public async Task Wrong_passwords_at_the_same_moment_are_all_counted()
    {
        var user = await api.CreateUserAsync();
        var clients = Enumerable.Range(0, 5).Select(_ => api.CreateHttpsClient()).ToList();

        await Task.WhenAll(clients.Select(client => client.LoginAsync(user.Email, "wrong")));

        var rightPassword = await clients[0].LoginAsync(user.Email, ApiFactory.Password);
        Assert.Equal(HttpStatusCode.Locked, rightPassword.StatusCode);
    }

    [Fact]
    public async Task Text_that_is_no_email_address_is_not_kept_in_the_audit_log()
    {
        var client = api.CreateHttpsClient();
        await client.LoginAsync("My-Secret-Password-7", "x");
        await client.LoginAsync("someone@else.test", "x");

        var details = await api.QueryAsync(db => db.AuditLogs.Where(a => a.Action == AuditActions.LoginFailed && a.UserId == null).Select(a => a.Details!).ToListAsync());

        Assert.DoesNotContain(details, d => d.Contains("My-Secret", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(details, d => d.Contains("someone@else.test", StringComparison.Ordinal));
    }
}
