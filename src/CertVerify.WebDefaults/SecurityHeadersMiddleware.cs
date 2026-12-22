using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace CertVerify.WebDefaults;

internal sealed class SecurityHeadersMiddleware(
    RequestDelegate next,
    IWebHostEnvironment environment,
    Func<HttpContext, string> contentSecurityPolicy)
{
    private const string OneYear = "max-age=31536000";

    public Task InvokeAsync(HttpContext http)
    {
        // Set at the last moment: the exception handler clears headers that were set earlier.
        http.Response.OnStarting(() =>
        {
            var headers = http.Response.Headers;
            headers.ContentSecurityPolicy = contentSecurityPolicy(http);
            headers.XFrameOptions = "DENY";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            // The camera only for our own pages: the scan page reads QR codes with it (US-19).
            headers["Permissions-Policy"] = "camera=(self), geolocation=(), microphone=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            // Staff answers hold personal data. An answer that may be kept says so itself.
            if (http.Request.Path.StartsWithSegments("/api") && headers.CacheControl.Count == 0)
            {
                headers.CacheControl = "no-store";
            }
            if (UsesHsts(http.Request))
            {
                headers.StrictTransportSecurity = OneYear;
            }
            return Task.CompletedTask;
        });
        return next(http);
    }

    /// <summary>Not for localhost: the browser would force HTTPS on every other project there too.</summary>
    private bool UsesHsts(HttpRequest request) =>
        request.IsHttps
        && !environment.IsDevelopment()
        && !string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase);
}
