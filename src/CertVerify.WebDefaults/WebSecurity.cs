using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CertVerify.WebDefaults;

/// <summary>Security settings of the API and the pages it sends (docs/09_Security_Checklist.md).</summary>
public static class WebSecurity
{
    /// <summary>Networks (CIDR) whose X-Forwarded-* headers are believed, besides loopback. For example the Docker network of Nginx.</summary>
    public const string KnownNetworksSetting = "ReverseProxy:KnownNetworks";

    /// <summary>
    /// When the pages stand on Vercel, its server passes the API calls on, from addresses that change. It adds this
    /// secret to each of them, and only then is the visitor's address in <see cref="VisitorAddressHeader"/> believed.
    /// </summary>
    public const string OriginSecretSetting = "ReverseProxy:Secret";

    private const string OriginSecretHeader = "X-Origin-Secret";
    private const string VisitorAddressHeader = "X-Vercel-Forwarded-For";

    public static void AddWebSecurity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Services.AddHttpContextAccessor();

        // Only known proxies are believed, so a visitor cannot fake an IP to escape the rate limit.
        var networks = builder.Configuration.GetSection(KnownNetworksSetting).Get<string[]>() ?? [];
        builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var network in networks)
            {
                forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
    }

    /// <summary>First in the pipeline: real client IP, then the headers on every answer, also errors.</summary>
    public static void UseWebSecurity(this WebApplication app, Func<HttpContext, string> contentSecurityPolicy)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseForwardedHeaders();
        var secret = app.Configuration[OriginSecretSetting];
        if (!string.IsNullOrEmpty(secret))
        {
            app.UseVisitorAddress(Encoding.UTF8.GetBytes(secret));
        }
        app.UseMiddleware<SecurityHeadersMiddleware>(contentSecurityPolicy);
        if (!app.Environment.IsDevelopment() && string.IsNullOrEmpty(secret) && !app.Configuration.GetSection(KnownNetworksSetting).GetChildren().Any())
        {
            app.Logger.LogWarning(
                "{Setting} and {Secret} are empty: behind a proxy on another machine or container, all visitors share one IP and one rate limit.",
                KnownNetworksSetting, OriginSecretSetting);
        }
    }

    private static void UseVisitorAddress(this WebApplication app, byte[] secret) =>
        app.Use((http, next) =>
        {
            var headers = http.Request.Headers;
            var isPassedOn = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(headers[OriginSecretHeader].ToString()), secret);
            if (isPassedOn && IPAddress.TryParse(headers[VisitorAddressHeader].ToString(), out var visitor))
            {
                http.Connection.RemoteIpAddress = visitor;
            }
            headers.Remove(OriginSecretHeader); // nothing after this needs it, so it cannot end up in a log
            return next(http);
        });
}
