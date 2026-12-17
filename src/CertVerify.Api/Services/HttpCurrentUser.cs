using System.Net;
using System.Security.Claims;
using CertVerify.Application.Common;

namespace CertVerify.Api.Services;

/// <summary>Reads the logged-in user and the client IP from the current HTTP request.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;

    public IPAddress? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress;
}
