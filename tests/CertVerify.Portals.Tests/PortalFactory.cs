using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Portals.Tests;

/// <summary>A real portal in production mode, with a fake API behind it. <typeparamref name="TPortal"/> is any type of that portal.</summary>
public sealed class PortalFactory<TPortal> : WebApplicationFactory<TPortal>
    where TPortal : class
{
    public FakeApi Api { get; } = new();

    /// <summary>Who is connected to the portal: the visitor, or the reverse proxy in front of it.</summary>
    public IPAddress RemoteIp { get; set; } = IPAddress.Loopback;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Api:BaseUrl", "https://api.test/");
        builder.UseSetting("ReverseProxy:KnownNetworks:0", "10.1.0.0/16");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter>(new RemoteIpFilter(this));
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Api));
            services.PostConfigureAll<Microsoft.Extensions.Http.HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(handler => handler.PrimaryHandler = Api));
        });
    }

    /// <summary>The host is not "localhost", because HSTS is never sent for localhost.</summary>
    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://portal.test"),
        AllowAutoRedirect = false,
    });

    private sealed class RemoteIpFilter(PortalFactory<TPortal> factory) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                http.Connection.RemoteIpAddress = factory.RemoteIp;
                return following(http);
            });
            next(app);
        };
    }
}

public sealed class FakeApi : HttpMessageHandler
{
    public string? LastForwardedFor { get; private set; }

    public bool Fails { get; set; }

    /// <summary>What the API answers when the portal swaps its refresh token.</summary>
    public HttpStatusCode RefreshStatus { get; set; } = HttpStatusCode.Unauthorized;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastForwardedFor = request.Headers.TryGetValues("X-Forwarded-For", out var values) ? string.Join(",", values) : null;
        if (Fails)
        {
            throw new InvalidOperationException("secret-internal-detail");
        }

        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        return request.RequestUri!.AbsolutePath switch
        {
            "/api/v1/auth/login" when body.Contains(KnownEmail, StringComparison.Ordinal) =>
                Json(HttpStatusCode.OK, """{"requiresTwoFactor":true,"challengeToken":"step"}"""),
            "/api/v1/auth/login" => Json(HttpStatusCode.Unauthorized, """{"title":"Email or password is wrong."}"""),
            "/api/v1/auth/2fa" => WithRefreshCookie(Json(HttpStatusCode.OK, """{"accessToken":"access","expiresIn":30}""")),
            "/api/v1/auth/refresh" => Json(RefreshStatus, """{"title":"No."}"""),
            "/api/v1/me" => Json(HttpStatusCode.OK, """{"id":"22222222-0000-0000-0000-000000000009","fullName":"Staff","email":"known@deb.test","roles":["Issuer"]}"""),
            _ => Json(HttpStatusCode.OK, """{"result":"Invalid","checkedAt":"2026-12-20T00:00:00Z"}"""),
        };
    }

    public const string KnownEmail = "known@deb.test";

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage WithRefreshCookie(HttpResponseMessage response)
    {
        response.Headers.Add("Set-Cookie", $"refreshToken={Guid.NewGuid():N}; path=/api/v1/auth; secure; httponly");
        return response;
    }

    // The same handler serves every client the portal makes.
    protected override void Dispose(bool disposing)
    {
    }
}
