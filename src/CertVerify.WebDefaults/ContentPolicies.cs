using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CertVerify.WebDefaults;

/// <summary>Content-Security-Policy values: what a browser may load and run on our pages.</summary>
public static class ContentPolicies
{
    private static readonly object NonceKey = new();

    /// <summary>The API serves no pages, so a browser may load nothing.</summary>
    public static string Api(HttpContext http) => "default-src 'none'; frame-ancestors 'none'";

    /// <summary>
    /// Only our own files. Inline scripts and onclick attributes do not run; the one inline script Blazor
    /// needs (the import map) carries this response's nonce.
    /// </summary>
    public static string Portal(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        // "dotnet watch" reloads the page through a socket on another local port.
        var isDevelopment = http.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
        var connect = isDevelopment ? "'self' ws://localhost:* wss://localhost:*" : "'self'";
        return "default-src 'self'; "
            + $"script-src 'self' 'nonce-{http.GetCspNonce()}'; "
            + "img-src 'self' data:; "
            + $"connect-src {connect}; "
            + "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    }

    /// <summary>
    /// A page stored as a file: only our own files, and the inline scripts with these SHA-256 hashes (base64).
    /// </summary>
    public static string StaticPage(IEnumerable<string> scriptHashes)
    {
        ArgumentNullException.ThrowIfNull(scriptHashes);
        return "default-src 'self'; "
            + $"script-src 'self'{string.Concat(scriptHashes.Select(hash => $" 'sha256-{hash}'"))}; "
            + "img-src 'self' data:; "
            + "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    }

    /// <summary>A random value for this response only; the same one for the header and the page.</summary>
    public static string GetCspNonce(this HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Items[NonceKey] is not string nonce)
        {
            nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            http.Items[NonceKey] = nonce;
        }
        return nonce;
    }
}
