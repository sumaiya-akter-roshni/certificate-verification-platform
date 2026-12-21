namespace CertVerify.Api.Auth;

/// <summary>
/// For the endpoints that work with only the refresh cookie: a page of another site must not call them in the
/// staff member's browser. Browsers tell where a request comes from, and scripts cannot change that.
/// Programs that are not browsers (Postman, the mobile app) send neither header and hold no one else's cookie.
/// </summary>
internal sealed class SameOriginFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        IsFromAnotherSite(context.HttpContext.Request)
            ? ValueTask.FromResult<object?>(ApiProblems.CrossSite())
            : next(context);

    private static bool IsFromAnotherSite(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite.Length > 0)
        {
            return fetchSite is not ("same-origin" or "none");
        }

        // Older browsers send only Origin.
        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0 && !origin.Equals($"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase);
    }
}
