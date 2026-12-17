using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>First login: a user without 2FA must add the authenticator before getting in.</summary>
public class TwoFactorSetupTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task New_user_sets_up_2fa_then_needs_the_code_next_time()
    {
        var user = await api.CreateUserAsync(twoFactor: false);
        var client = api.CreateHttpsClient();

        var login = await (await client.LoginAsync(user.Email, ApiFactory.Password)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(login.GetProperty("requiresTwoFactorSetup").GetBoolean());
        var setupToken = login.GetProperty("setupToken").GetString();

        var setup = await (await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken })).Content.ReadFromJsonAsync<JsonElement>();
        var key = setup.GetProperty("sharedKey").GetString()!;
        Assert.StartsWith("otpauth://totp/", setup.GetProperty("authenticatorUri").GetString());

        var enable = await client.PostAsJsonAsync("/api/v1/auth/2fa/enable", new { setupToken, code = Totp.Code(key) });
        Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
        Assert.NotNull(AuthClient.RefreshTokenFrom(enable));

        var secondLogin = await (await client.LoginAsync(user.Email, ApiFactory.Password)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(secondLogin.GetProperty("requiresTwoFactor").GetBoolean());
    }

    [Fact]
    public async Task Wrong_first_code_does_not_turn_2fa_on()
    {
        var user = await api.CreateUserAsync(twoFactor: false);
        var client = api.CreateHttpsClient();
        var login = await (await client.LoginAsync(user.Email, ApiFactory.Password)).Content.ReadFromJsonAsync<JsonElement>();
        var setupToken = login.GetProperty("setupToken").GetString();
        var setup = await (await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken })).Content.ReadFromJsonAsync<JsonElement>();

        var enable = await client.PostAsJsonAsync("/api/v1/auth/2fa/enable",
            new { setupToken, code = Totp.WrongCode(setup.GetProperty("sharedKey").GetString()!) });

        Assert.Equal(HttpStatusCode.Unauthorized, enable.StatusCode);
        var again = await (await client.LoginAsync(user.Email, ApiFactory.Password)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(again.GetProperty("requiresTwoFactorSetup").GetBoolean());
    }

    [Fact]
    public async Task Setup_token_cannot_skip_the_code_for_a_user_with_2fa()
    {
        var user = await api.CreateUserAsync(twoFactor: true);
        var client = api.CreateHttpsClient();
        var challenge = await client.ChallengeTokenAsync(user);

        var response = await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken = challenge });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
