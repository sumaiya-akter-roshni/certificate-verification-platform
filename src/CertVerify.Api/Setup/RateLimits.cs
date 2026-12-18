using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace CertVerify.Api.Setup;

/// <summary>
/// Per IP (docs/05_API_Design.md section 1): login 10 requests a minute, public verify 30.
/// Over the limit: 429 with Retry-After.
/// </summary>
internal static class RateLimits
{
    public const string LoginPolicy = "login";
    public const string PublicPolicy = "public";
    private const int DefaultLoginPerMinute = 10;
    private const int DefaultPublicPerMinute = 30;

    public static IServiceCollection AddApiRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var loginPerMinute = configuration.GetValue("RateLimits:LoginPerMinute", DefaultLoginPerMinute);
        var publicPerMinute = configuration.GetValue("RateLimits:PublicPerMinute", DefaultPublicPerMinute);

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

            limiter.AddPolicy(LoginPolicy, http => PerIpPerMinute(http, loginPerMinute));
            limiter.AddPolicy(PublicPolicy, http => PerIpPerMinute(http, publicPerMinute));
        });
    }

    private static RateLimitPartition<string> PerIpPerMinute(HttpContext http, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
}
