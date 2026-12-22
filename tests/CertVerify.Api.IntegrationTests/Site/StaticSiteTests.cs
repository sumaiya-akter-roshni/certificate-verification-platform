using System.Net;
using System.Security.Cryptography;
using System.Text;
using CertVerify.Api.IntegrationTests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CertVerify.Api.IntegrationTests.Site;

/// <summary>The API sends the pages built from web/. Here small stand-in pages are used.</summary>
public sealed class StaticSiteTests : IClassFixture<ApiFactory>, IDisposable
{
    private const string HomeScript = "self.home = 1;\n// \u0986";
    private const string QrScript = "self.qr = 1;";

    private readonly string _root = Directory.CreateTempSubdirectory("certverify-site-").FullName;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public StaticSiteTests(ApiFactory api)
    {
        Write("index.html", $"<title>Home</title><script src=\"/_next/static/a.js\" async=\"\"></script><script>{HomeScript}</script>");
        Write("v/index.html", $"<title>QR</title><script id=\"x\">{QrScript}</script>");
        Write("404.html", "<title>Unknown</title>");
        Write("404/index.html", "<title>Unknown</title>");
        Write("_next/static/a.js", "1");
        Write("sw.js", "1");
        _app = api.WithWebHostBuilder(web => web.UseEnvironment("Production").UseWebRoot(_root));
        _client = _app.CreateClient(new() { BaseAddress = new Uri("https://site.test"), AllowAutoRedirect = false });
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("/", "Home")]
    [InlineData("/v/AbC_123-xyz0", "QR")]
    [InlineData("/v/AbC_123-xyz0/", "QR")]
    public async Task A_page_is_sent_for_its_address(string path, string title)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"<title>{title}</title>", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/v/a/b")]
    [InlineData("/404/x")]
    public async Task An_unknown_address_gets_the_not_found_page(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<title>Unknown</title>", await response.Content.ReadAsStringAsync());
        Assert.Contains("default-src 'self'", Policy(response));
    }

    [Fact]
    public async Task Each_page_allows_only_its_own_inline_scripts()
    {
        var home = Policy(await _client.GetAsync("/"));
        var qr = Policy(await _client.GetAsync("/v/AbC_123-xyz0"));

        Assert.Contains($"script-src 'self' 'sha256-{Hash(HomeScript)}';", home);
        Assert.Contains($"script-src 'self' 'sha256-{Hash(QrScript)}';", qr);
        Assert.DoesNotContain("unsafe", home + qr);
    }

    [Fact]
    public async Task The_service_worker_may_get_our_own_files_and_other_files_nothing()
    {
        Assert.Equal("default-src 'self'; frame-ancestors 'none'", Policy(await _client.GetAsync("/sw.js")));
        Assert.Contains("default-src 'none'", Policy(await _client.GetAsync("/_next/static/a.js")));
    }

    [Fact]
    public async Task Pages_have_the_other_security_headers_too()
    {
        var headers = (await _client.GetAsync("/")).Headers;

        Assert.Equal("DENY", headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", headers.GetValues("Referrer-Policy").Single());
        Assert.True(headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Files_with_a_hash_in_their_name_are_kept_by_the_browser()
    {
        var response = await _client.GetAsync("/_next/static/a.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
    }

    [Theory]
    [InlineData("GET", "/api/v1/no-such-endpoint", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/certificates", HttpStatusCode.Unauthorized)]
    [InlineData("GET", "/api/v1/auth/login", HttpStatusCode.MethodNotAllowed)]
    [InlineData("POST", "/", HttpStatusCode.NotFound)]
    public async Task The_API_still_answers_for_its_own_addresses(string method, string path, HttpStatusCode expected)
    {
        var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(expected, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("default-src 'none'", Policy(response));
    }

    private void Write(string path, string content)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    private static string Hash(string script) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));

    private static string Policy(HttpResponseMessage response) => response.Headers.GetValues("Content-Security-Policy").Single();
}
