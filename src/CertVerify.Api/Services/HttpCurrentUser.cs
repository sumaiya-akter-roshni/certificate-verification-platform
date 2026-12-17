using System.Net;
using System.Security.Claims;
using CertVerify.Application.Common;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CertVerify.Api.Services;

/// <summary>Reads the logged-in user and the client IP from the current HTTP request.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : null;

    public IPAddress? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress;
}
