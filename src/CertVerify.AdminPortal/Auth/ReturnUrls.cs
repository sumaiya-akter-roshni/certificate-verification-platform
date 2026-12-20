namespace CertVerify.AdminPortal.Auth;

public static class ReturnUrls
{
    /// <summary>
    /// The page to open after login. Only paths inside this site, so a link cannot send the user to another
    /// site. Control characters are refused too: browsers drop them, which turns "/(tab)/evil.example" into "//evil.example".
    /// </summary>
    public static string Safe(string? url) =>
        url is ['/', ..] && url is not ['/', '/' or '\\', ..] && !url.Any(char.IsControl) ? url : "/";
}
