namespace CertVerify.Api.Auth;

/// <summary>The refresh token lives only in an HttpOnly cookie that scripts cannot read.</summary>
internal static class RefreshCookie
{
    public const string Name = "refreshToken";
    public const string Path = "/api/v1/auth";

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAt) =>
        response.Cookies.Append(Name, token, Options(expiresAt));

    public static string Read(HttpRequest request) => request.Cookies[Name] ?? "";

    public static void Clear(HttpResponse response) => response.Cookies.Delete(Name, Options(expiresAt: null));

    private static CookieOptions Options(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true,
    };
}
