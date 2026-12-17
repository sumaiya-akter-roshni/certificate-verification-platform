using System.Net.Http.Headers;
using CertVerify.AdminPortal.Auth;
using Microsoft.AspNetCore.Authentication;

namespace CertVerify.AdminPortal.Api;

/// <summary>Adds the signed-in staff member's access token (kept in the portal cookie) to each API call.</summary>
public sealed class BearerTokenHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var http = accessor.HttpContext ?? throw new InvalidOperationException("API calls need the current HTTP request.");
        var session = await http.AuthenticateAsync(PortalSession.Scheme);
        var token = session.Properties is null ? null : PortalSession.GetAccessToken(session.Properties);
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
