using System.Net;
using System.Text.RegularExpressions;
using CertVerify.AdminPortal.Auth;

namespace CertVerify.Portals.Tests;

public sealed partial class AdminPortalTests(PortalFactory<AdminPortal.Components.App> portal) : PortalSecurityTests<AdminPortal.Components.App>(portal)
{
    protected override string FormPage => "/login";

    [GeneratedRegex("""name="__RequestVerificationToken" value="(?<token>[^"]+)""")]
    private static partial Regex AntiforgeryToken();

    private static FormUrlEncodedContent LoginForm(string? token) => new(new Dictionary<string, string>
    {
        ["_handler"] = "password",
        ["__RequestVerificationToken"] = token ?? "",
        ["Password.Email"] = "staff@deb.test",
        ["Password.Password"] = "wrong-password",
    });

    [Fact]
    public async Task Login_sends_the_staff_members_IP_so_one_person_cannot_use_up_everyones_attempts()
    {
        using var browser = Portal.Browser();
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.20");
        var token = AntiforgeryToken().Match(await browser.GetStringAsync("/login")).Groups["token"].Value;

        var response = await browser.PostAsync("/login", LoginForm(token));

        Assert.Contains("Email or password is wrong.", await response.Content.ReadAsStringAsync());
        Assert.Equal("198.51.100.20", Portal.Api.LastForwardedFor);
    }

    /// <summary>The access token is nearly over, so the portal asks for a new one on the next request.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HttpStatusCode.Redirect)] // refused: sign in again
    [InlineData(HttpStatusCode.TooManyRequests, HttpStatusCode.OK)] // only busy: stay signed in
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK)]
    public async Task Only_a_refused_refresh_token_ends_the_session(HttpStatusCode refresh, HttpStatusCode expected)
    {
        using var browser = Portal.Browser();
        var token = AntiforgeryToken().Match(await browser.GetStringAsync("/login")).Groups["token"].Value;
        var codePage = await browser.PostAsync("/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "password",
            ["__RequestVerificationToken"] = token,
            ["Password.Email"] = FakeApi.KnownEmail,
            ["Password.Password"] = "right-password",
        }));
        token = AntiforgeryToken().Match(await codePage.Content.ReadAsStringAsync()).Groups["token"].Value;
        var signedIn = await browser.PostAsync("/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "code",
            ["__RequestVerificationToken"] = token,
            ["Code.StepToken"] = "step",
            ["Code.Code"] = "123456",
        }));
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);

        Portal.Api.RefreshStatus = refresh;
        var response = await browser.GetAsync("/certificates/22222222-0000-0000-0000-000000000001/certificate.pdf");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task A_form_without_the_antiforgery_token_is_refused()
    {
        using var browser = Portal.Browser();

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/login", LoginForm(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/logout", null)).StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/certificates")]
    [InlineData("/certificates/new")]
    [InlineData("/approvals")]
    [InlineData("/certificates/22222222-0000-0000-0000-000000000001")]
    [InlineData("/certificates/22222222-0000-0000-0000-000000000001/certificate.pdf")]
    public async Task Staff_pages_ask_for_a_login(string path)
    {
        using var browser = Portal.Browser();

        var response = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login", response.Headers.Location!.AbsolutePath);
    }

    [Theory]
    [InlineData("/certificates?status=Draft", "/certificates?status=Draft")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("certificates", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("/\t/evil.example", "/")]
    [InlineData("/\n/evil.example", "/")]
    [InlineData("javascript:alert(1)", "/")]
    public void After_login_only_pages_of_this_site_are_opened(string? url, string expected)
    {
        Assert.Equal(expected, ReturnUrls.Safe(url));
    }
}
