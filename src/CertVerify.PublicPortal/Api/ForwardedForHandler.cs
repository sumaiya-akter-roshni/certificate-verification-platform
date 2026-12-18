namespace CertVerify.PublicPortal.Api;

/// <summary>
/// Passes the visitor's IP to the API, so its rate limit and verification log count each visitor and not
/// the portal. The API believes this header only from proxies it knows.
/// </summary>
public sealed class ForwardedForHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (accessor.HttpContext?.Connection.RemoteIpAddress is { } ip)
        {
            request.Headers.Remove("X-Forwarded-For");
            request.Headers.Add("X-Forwarded-For", ip.ToString());
        }
        return base.SendAsync(request, cancellationToken);
    }
}
