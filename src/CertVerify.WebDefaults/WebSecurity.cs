using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CertVerify.WebDefaults;

/// <summary>Security settings shared by the API and both portals (docs/09_Security_Checklist.md).</summary>
public static class WebSecurity
{
    /// <summary>Networks (CIDR) whose X-Forwarded-* headers are believed, besides loopback. For example the Docker network of Nginx.</summary>
    public const string KnownNetworksSetting = "ReverseProxy:KnownNetworks";

    public static void AddWebSecurity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<ForwardedForHandler>();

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

    /// <summary>First in the pipeline: real client IP, then then headers on every answer, also errors.</summary>
    public static void UseWebSecurity(this WebApplication app, Func<HttpContext, string> contentSecurityPolicy)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseForwardedHeaders();
        app.UseMiddleware<SecurityHeadersMiddleware>(contentSecurityPolicy);
        if (!app.Environment.IsDevelopment() && !app.Configuration.GetSection(KnownNetworksSetting).GetChildren().Any())
        {
            app.Logger.LogWarning(
                "{Setting} is empty: behind a proxy on another machine or container, all visitors share one IP and one rate limit.",
                KnownNetworksSetting);
        }
    }
}
