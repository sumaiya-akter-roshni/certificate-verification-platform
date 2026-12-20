using Microsoft.AspNetCore.Http;

namespace CertVerify.WebDefaults;

/// <summary>
/// Passes the visitor's IP from a portal to the API, so the API's rate limits, audit log and verification
/// log see each person and not the portal. The API believes this header only from proxies it knows.
/// </summary>
public sealed class ForwardedForHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (accessor.HttpContext?.Connection.RemoteIpAddress is { } ip)
        {
            request.Headers.Remove("X-Forwarded-For");
            request.Headers.Add("X-Forwarded-For", ip.ToString());
        }
        return base.SendAsync(request, cancellationToken);
    }
}
