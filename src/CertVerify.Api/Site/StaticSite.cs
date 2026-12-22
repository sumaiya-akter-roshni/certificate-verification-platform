using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CertVerify.WebDefaults;
using Microsoft.Extensions.FileProviders;

namespace CertVerify.Api.Site;

/// <summary>
/// The web pages: the files that "npm run build" in web/ makes, copied to wwwroot. Without them the API runs alone.
/// </summary>
internal static class StaticSite
{
    private const string NotFoundFile = "404.html";
    private const string QrPage = "/v";
    private const string ServiceWorker = "/sw.js";
    private static readonly string[] NotPages = ["/api", "/health", "/.well-known", "/swagger", "/openapi"];
    private static readonly object PolicyKey = new();

    private sealed record Page(byte[] Html, string ContentSecurityPolicy);

    /// <summary>The policy of the page or service worker that is being sent, or null for every other answer.</summary>
    public static string? PagePolicy(HttpContext http) => http.Items[PolicyKey] as string;

    public static void UseStaticSite(this WebApplication app)
    {
        var files = app.Environment.WebRootFileProvider;
        var pages = ReadPages(files);
        if (pages.Count == 0)
        {
            app.Logger.LogInformation("There are no web pages in wwwroot. Only the API runs.");
            return;
        }
        var notFound = files.GetFileInfo(NotFoundFile) is { Exists: true } file ? ReadPage(file) : null;

        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                // The names of these files change with their content.
                var isHashed = context.Context.Request.Path.StartsWithSegments("/_next/static");
                context.Context.Response.Headers.CacheControl = isHashed ? "public, max-age=31536000, immutable" : "no-cache";
                if (context.Context.Request.Path == ServiceWorker)
                {
                    context.Context.Items[PolicyKey] = ContentPolicies.ServiceWorker;
                }
            },
        });

        app.Use((http, next) =>
        {
            var path = http.Request.Path;
            var isRead = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
            if (!isRead || NotPages.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                return next(http);
            }
            if (pages.TryGetValue(PageOf(path), out var page))
            {
                return SendAsync(http, page, StatusCodes.Status200OK);
            }
            return notFound is null ? next(http) : SendAsync(http, notFound, StatusCodes.Status404NotFound);
        });
    }

    /// <summary>The address without a slash at the end. Every QR link /v/{token} is the same page.</summary>
    private static string PageOf(PathString path)
    {
        var trimmed = "/" + path.Value!.Trim('/');
        var isQrLink = path.StartsWithSegments(QrPage, out var token) && token.Value!.Trim('/') is { Length: > 0 } rest && !rest.Contains('/');
        return isQrLink ? QrPage : trimmed;
    }

    private static Dictionary<string, Page> ReadPages(IFileProvider files)
    {
        var pages = new Dictionary<string, Page>(StringComparer.Ordinal);
        AddFolder("");
        return pages;

        void AddFolder(string folder)
        {
            foreach (var entry in files.GetDirectoryContents(folder))
            {
                // "_next" and "_not-found" are made by Next.js for itself, "404" is the page for unknown addresses.
                if (entry.IsDirectory && !entry.Name.StartsWith('_') && entry.Name != "404")
                {
                    AddFolder($"{folder}/{entry.Name}");
                }
                else if (entry.Name == "index.html")
                {
                    pages.Add(folder.Length == 0 ? "/" : folder, ReadPage(entry));
                }
            }
        }
    }

    private static Page ReadPage(IFileInfo file)
    {
        using var stream = file.CreateReadStream();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        var html = copy.ToArray();
        return new Page(html, ContentPolicies.StaticPage(InlineScriptHashes(Encoding.UTF8.GetString(html))));
    }

    /// <summary>A stored page cannot carry a new nonce each time, so its own inline scripts are allowed by their hash.</summary>
    private static IEnumerable<string> InlineScriptHashes(string html) =>
        InlineScript.Matches(html)
            .Select(script => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script.Groups[1].Value))))
            .Distinct();

    private static readonly Regex InlineScript = new(
        @"<script(?![^>]*\ssrc=)[^>]*>(.*?)</script>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(5));

    private static Task SendAsync(HttpContext http, Page page, int status)
    {
        http.Items[PolicyKey] = page.ContentSecurityPolicy;
        http.Response.StatusCode = status;
        http.Response.ContentType = "text/html; charset=utf-8";
        http.Response.ContentLength = page.Html.Length;
        http.Response.Headers.CacheControl = "no-cache";
        return HttpMethods.IsHead(http.Request.Method) ? Task.CompletedTask : http.Response.Body.WriteAsync(page.Html).AsTask();
    }
}
