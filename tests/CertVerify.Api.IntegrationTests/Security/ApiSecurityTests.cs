using System.Net;
using System.Net.Http.Json;
using System.Text;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Security;

/// <summary>API rules from docs/09_Security_Checklist.md.</summary>
public class ApiSecurityTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string VerifyUrl = "/api/v1/public/verify/AbC_123-xyz0";

    /// <summary>Every endpoint open without a login. Add to this list only on purpose.</summary>
    private static readonly string[] OpenEndpoints =
    [
        "ANY /health",
        "GET /.well-known/certificate-keys",
        "POST /api/v1/auth/invite/accept",
        "POST /api/v1/auth/login",
        "POST /api/v1/auth/2fa",
        "POST /api/v1/auth/2fa/setup",
        "POST /api/v1/auth/2fa/enable",
        "POST /api/v1/auth/refresh",
        "POST /api/v1/auth/logout",
        "GET /api/v1/public/verify/{token}",
        "GET /api/v1/public/ledger/head",
        "GET /api/v1/public/ledger/roots",
        "GET /api/v1/public/ledger/entries/{sequence:long}",
        "POST /api/v1/public/verify/number",
        "POST /api/v1/public/verify/search",
        "POST /api/v1/public/verify/qr",
    ];

    private WebApplicationFactory<Program> Production(Action<IServiceCollection>? services = null) => api.WithWebHostBuilder(web =>
    {
        web.UseEnvironment("Production");
        web.ConfigureTestServices(services ?? (_ => { }));
    });

    private static HttpClient ClientOf(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = new Uri("https://api.test"), AllowAutoRedirect = false });

    [Fact]
    public async Task Every_endpoint_needs_a_login_except_the_listed_ones()
    {
        await using var app = Production();
        using var _ = app.CreateClient();

        var open = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null || e.Metadata.GetMetadata<IAuthorizeData>() is null)
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                .Select(method => $"{method} /{e.RoutePattern.RawText!.Trim('/')}"));

        Assert.Equal(OpenEndpoints.Order(), open.Distinct().Order());
    }

    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/api/v1/certificates", HttpStatusCode.Unauthorized)]
    [InlineData("/no-such-page", HttpStatusCode.NotFound)]
    [InlineData("/swagger/index.html", HttpStatusCode.NotFound)]
    [InlineData("/openapi/v1.json", HttpStatusCode.NotFound)] // the API description is for development only
    public async Task Every_answer_has_the_security_headers(string path, HttpStatusCode expected)
    {
        await using var app = Production();
        using var client = ClientOf(app);

        var response = await client.GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("max-age=31536000", response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Fact]
    public async Task A_crash_shows_no_internal_detail()
    {
        await using var app = Production(services => services.AddScoped<IIssuedRecordReader>(_ => throw new InvalidOperationException("secret-internal-detail")));
        using var client = ClientOf(app);

        var response = await client.GetAsync(VerifyUrl);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-internal-detail", body);
        Assert.DoesNotContain("Exception", body);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"year":"not a number"}""")]
    public async Task Broken_JSON_is_a_plain_bad_request(string json)
    {
        await using var app = Production();
        using var client = ClientOf(app);

        var response = await client.PostAsync("/api/v1/public/verify/search", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("Exception", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task All_requests_of_one_IP_together_are_limited()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("RateLimits:TotalPerMinute", "2"));
        using var client = ClientOf(app);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me")).StatusCode);
        var refused = await client.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter);
    }

    [Fact]
    public async Task Login_attempts_are_counted_per_person_behind_the_proxy()
    {
        await using var app = api.WithWebHostBuilder(web =>
        {
            web.UseSetting("RateLimits:LoginPerMinute", "1");
            web.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new CallsComeFrom(IPAddress.Loopback)));
        });
        using var client = ClientOf(app);

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFromAsync(client, "198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFromAsync(client, "198.51.100.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFromAsync(client, "198.51.100.2"));

        // One home owns a whole IPv6 /64 block; changing the last part is not a new visitor.
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFromAsync(client, "2001:db8:1:1::1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFromAsync(client, "2001:db8:1:1::2"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFromAsync(client, "2001:db8:1:2::1"));
    }

    [Theory]
    [InlineData("10.1.2.3", HttpStatusCode.Unauthorized)] // our proxy: a new visitor has their own attempts
    [InlineData("203.0.113.9", HttpStatusCode.TooManyRequests)] // a visitor who makes up new addresses
    public async Task Only_a_known_proxy_may_tell_the_visitors_IP(string caller, HttpStatusCode secondVisitor)
    {
        await using var app = api.WithWebHostBuilder(web =>
        {
            web.UseSetting("RateLimits:LoginPerMinute", "1");
            web.UseSetting("ReverseProxy:KnownNetworks:0", "10.1.0.0/16");
            web.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new CallsComeFrom(IPAddress.Parse(caller))));
        });
        using var client = ClientOf(app);

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFromAsync(client, "198.51.100.1"));
        Assert.Equal(secondVisitor, await LoginFromAsync(client, "198.51.100.2"));
    }

    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/certificates")]
    [InlineData("/api/v1/audit-logs")]
    public async Task Staff_answers_are_not_kept_by_a_browser_or_a_server_between(string path)
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task HTTP_is_redirected_to_HTTPS()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("https_port", "443"));
        using var client = app.CreateClient(new() { BaseAddress = new Uri("http://api.test"), AllowAutoRedirect = false });

        var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task An_unknown_email_costs_the_same_password_check_as_a_real_one()
    {
        var user = await api.CreateUserAsync();
        var switchedOff = await api.CreateUserAsync(active: false);
        var hasher = new CountingHasher();
        await using var app = api.WithWebHostBuilder(web => web.ConfigureTestServices(services => services.AddSingleton<IPasswordHasher<ApplicationUser>>(hasher)));
        using var client = ClientOf(app);

        foreach (var email in new[] { user.Email, switchedOff.Email, "nobody@deb.test" })
        {
            hasher.Checks = 0;
            var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "wrong" });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(1, hasher.Checks);
        }
    }

    [Fact]
    public async Task A_very_long_email_is_refused_and_not_saved_in_the_audit_log()
    {
        using var client = api.CreateHttpsClient();
        var email = new string('a', 5000) + "@deb.test";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "x" })).StatusCode);

        var details = await api.QueryAsync(db => db.AuditLogs.Select(a => a.Details).ToListAsync());
        Assert.DoesNotContain(details, d => d?.Length > 1000);
    }

    private static async Task<HttpStatusCode> LoginFromAsync(HttpClient client, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { email = "nobody@deb.test", password = "x" }) };
        request.Headers.Add("X-Forwarded-For", ip);
        return (await client.SendAsync(request)).StatusCode;
    }

    private sealed class CallsComeFrom(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                http.Connection.RemoteIpAddress = address;
                return following(http);
            });
            next(app);
        };
    }

    private sealed class CountingHasher : PasswordHasher<ApplicationUser>
    {
        public int Checks { get; set; }

        public override PasswordVerificationResult VerifyHashedPassword(ApplicationUser user, string hashedPassword, string providedPassword)
        {
            Checks++;
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
