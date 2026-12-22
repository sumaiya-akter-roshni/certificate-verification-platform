using Microsoft.AspNetCore.Http;

namespace CertVerify.WebDefaults;

/// <summary>Content-Security-Policy values: what a browser may load and run on our pages.</summary>
public static class ContentPolicies
{
    /// <summary>For the answers of the API itself: a browser may load nothing.</summary>
    public static string Api(HttpContext http) => "default-src 'none'; frame-ancestors 'none'";

    /// <summary>For the service worker. It follows the policy of its own file, and gets our pages and files to keep them offline.</summary>
    public const string ServiceWorker = "default-src 'self'; frame-ancestors 'none'";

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
}
