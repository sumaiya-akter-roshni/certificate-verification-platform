using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace CertVerify.Api.Setup;

/// <summary>
/// Per IP (docs/05_API_Design.md section 1): login 10 requests a minute, public verify 30, refresh and logout 60,
/// everything together 600.
/// Over the limit: 429 with Retry-After.
/// </summary>
internal static class RateLimits
{
    public const string LoginPolicy = "login";
    public const string PublicPolicy = "public";
    public const string SessionPolicy = "session";
    private const int DefaultLoginPerMinute = 10;
    private const int DefaultPublicPerMinute = 30;
    private const int DefaultSessionPerMinute = 60; // every page load of a staff member asks once, and an office shares one address
    private const int DefaultTotalPerMinute = 600;

    /// <param name="policy">Null for all requests together.</param>
    public static int PerMinute(IConfiguration configuration, string? policy) => policy switch
    {
        LoginPolicy => configuration.GetValue("RateLimits:LoginPerMinute", DefaultLoginPerMinute),
        PublicPolicy => configuration.GetValue("RateLimits:PublicPerMinute", DefaultPublicPerMinute),
        SessionPolicy => configuration.GetValue("RateLimits:SessionPerMinute", DefaultSessionPerMinute),
        null => configuration.GetValue("RateLimits:TotalPerMinute", DefaultTotalPerMinute),
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "This API has no such limit."),
    };

    public static IServiceCollection AddApiRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var loginPerMinute = PerMinute(configuration, LoginPolicy);
        var publicPerMinute = PerMinute(configuration, PublicPolicy);
        var sessionPerMinute = PerMinute(configuration, SessionPolicy);
        var totalPerMinute = PerMinute(configuration, policy: null);

        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }
                return ValueTask.CompletedTask;
            };

            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => PerIpPerMinute(http, totalPerMinute));
            limiter.AddPolicy(LoginPolicy, http => PerIpPerMinute(http, loginPerMinute));
            limiter.AddPolicy(PublicPolicy, http => PerIpPerMinute(http, publicPerMinute));
            limiter.AddPolicy(SessionPolicy, http => PerIpPerMinute(http, sessionPerMinute));
        });
    }

    /// <summary>One home gets a whole /64 block of IPv6 addresses, so the block counts as one visitor.</summary>
    private static string VisitorKey(IPAddress? ip) => ip switch
    {
        null => "unknown",
        { IsIPv4MappedToIPv6: true } => ip.MapToIPv4().ToString(),
        { AddressFamily: AddressFamily.InterNetworkV6 } => Convert.ToHexString(ip.GetAddressBytes().AsSpan(0, 8)),
        _ => ip.ToString(),
    };

    private static RateLimitPartition<string> PerIpPerMinute(HttpContext http, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(
            VisitorKey(http.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
}
