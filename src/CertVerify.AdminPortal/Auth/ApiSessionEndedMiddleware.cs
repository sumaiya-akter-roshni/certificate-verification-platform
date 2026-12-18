using CertVerify.AdminPortal.Api;
using Microsoft.AspNetCore.Authentication;

namespace CertVerify.AdminPortal.Auth;

/// <summary>
/// When any API call made for this request gets 401, the staff member's API session is over:
/// sign them out of the portal cookie and send them to the login page, which brings them back here.
/// A 403 is not touched: the pages show it as before.
/// </summary>
public sealed class ApiSessionEndedMiddleware(RequestDelegate next, ILogger<ApiSessionEndedMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (Exception ex) when (IsApiUnauthorized(ex) && !http.Response.HasStarted)
        {
            logger.LogInformation("The API no longer accepts the session for {Path}; signing the user out.", http.Request.Path);
            // Clear first: it also drops headers, and the sign-out's cookie deletion must survive.
            http.Response.Clear();
            await http.SignOutAsync(PortalSession.Scheme);
            http.Response.Redirect(LoginUrl(http.Request));
        }
    }

    /// <summary>The login page with the current page (path and query) as its ReturnUrl.</summary>
    public static string LoginUrl(HttpRequest request)
    {
        var returnUrl = request.PathBase + request.Path + request.QueryString;
        return request.PathBase + "/login?ReturnUrl=" + Uri.EscapeDataString(returnUrl.ToString());
    }

    private static bool IsApiUnauthorized(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is ApiUnauthorizedException)
            {
                return true;
            }
        }
        return false;
    }
}
