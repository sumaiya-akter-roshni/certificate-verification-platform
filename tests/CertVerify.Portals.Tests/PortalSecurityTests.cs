using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;

namespace CertVerify.Portals.Tests;

/// <summary>Rules both portals must follow (docs/09_Security_Checklist.md).</summary>
public abstract partial class PortalSecurityTests<TPortal>(PortalFactory<TPortal> portal) : IClassFixture<PortalFactory<TPortal>>
    where TPortal : class
{
    protected PortalFactory<TPortal> Portal { get; } = portal;

    /// <summary>A page with a form that everyone can open.</summary>
    protected abstract string FormPage { get; }

    [GeneratedRegex("""<script(?![^>]*\bsrc=)(?<attributes>[^>]*)>""")]
    private static partial Regex InlineScript();

    [GeneratedRegex("""<[^>]+\s(on[a-z]+|style)=""")]
    private static partial Regex InlineHandlerOrStyle();

    [GeneratedRegex("'nonce-(?<nonce>[^']+)'")]
    private static partial Regex Nonce();

    [Theory]
    [InlineData(null)]
    [InlineData("/no-such-page")]
    public async Task Every_page_has_the_security_headers(string? path)
    {
        using var browser = Portal.Browser();

        var response = await browser.GetAsync(path ?? FormPage);

        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe-", policy);
        Assert.DoesNotContain("localhost", policy);
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("max-age=31536000", response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Fact]
    public async Task Inline_scripts_carry_this_answers_nonce_and_there_are_no_inline_handlers()
    {
        using var browser = Portal.Browser();

        var first = await browser.GetAsync(FormPage);
        var second = await browser.GetAsync(FormPage);

        var html = await first.Content.ReadAsStringAsync();
        var nonce = NonceOf(first);
        Assert.NotEmpty(InlineScript().Matches(html));
        Assert.All(InlineScript().Matches(html), script => Assert.Contains(nonce, WebUtility.HtmlDecode(script.Groups["attributes"].Value)));
        Assert.DoesNotMatch(InlineHandlerOrStyle(), html);
        Assert.NotEqual(nonce, NonceOf(second));
    }

    private static string NonceOf(HttpResponseMessage response) =>
        Nonce().Match(response.Headers.GetValues("Content-Security-Policy").Single()).Groups["nonce"].Value;

    [Fact]
    public async Task The_antiforgery_cookie_is_sent_over_HTTPS_only_and_hidden_from_scripts()
    {
        using var browser = Portal.Browser();

        var response = await browser.GetAsync(FormPage);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.Contains("Antiforgery", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task No_cookie_is_ever_given_over_plain_HTTP()
    {
        using var client = Portal.CreateClient(new() { BaseAddress = new Uri("http://portal.test"), AllowAutoRedirect = false });

        var response = await client.GetAsync(FormPage);

        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task HTTP_is_redirected_to_HTTPS()
    {
        using var client = Portal.WithWebHostBuilder(web => web.UseSetting("https_port", "443"))
            .CreateClient(new() { BaseAddress = new Uri("http://portal.test"), AllowAutoRedirect = false });

        var response = await client.GetAsync(FormPage);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location!.Scheme);
    }
}
