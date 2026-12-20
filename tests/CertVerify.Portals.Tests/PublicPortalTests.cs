using System.Net;

namespace CertVerify.Portals.Tests;

public sealed class PublicPortalTests(PortalFactory<PublicPortal.Components.App> portal) : PortalSecurityTests<PublicPortal.Components.App>(portal)
{
    protected override string FormPage => "/?by=roll";

    [Theory]
    [InlineData("127.0.0.1", "198.51.100.7")] // a proxy on this machine
    [InlineData("10.1.2.3", "198.51.100.7")] // a proxy in ReverseProxy:KnownNetworks
    [InlineData("203.0.113.9", "203.0.113.9")] // a visitor who fakes the header
    public async Task The_API_gets_the_visitors_IP_and_only_known_proxies_are_believed(string remoteIp, string expected)
    {
        using var browser = Portal.Browser();
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");

        Portal.RemoteIp = IPAddress.Parse(remoteIp);
        try
        {
            (await browser.GetAsync("/v/AAAAAAAAAAAA")).EnsureSuccessStatusCode();
        }
        finally
        {
            Portal.RemoteIp = IPAddress.Loopback;
        }

        Assert.Equal(expected, Portal.Api.LastForwardedFor);
    }

    [Fact]
    public async Task An_error_page_shows_no_internal_detail()
    {
        Portal.Api.Fails = true;
        try
        {
            using var browser = Portal.Browser();

            var response = await browser.GetAsync("/v/AAAAAAAAAAAA");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.True(response.Headers.Contains("Content-Security-Policy"));
            Assert.True(response.Headers.Contains("Strict-Transport-Security"));
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("Something went wrong", html);
            Assert.DoesNotContain("secret-internal-detail", html);
            Assert.DoesNotContain("Exception", html);
            Assert.DoesNotContain("Development", html);
        }
        finally
        {
            Portal.Api.Fails = false;
        }
    }
}
