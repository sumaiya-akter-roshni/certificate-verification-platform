using System.Net;

namespace CertVerify.Application.Common;

/// <summary>Who is making the current request. The API gives the implementation. Background jobs run as nobody.</summary>
public interface ICurrentUser
{
    /// <summary>Null when nobody is logged in.</summary>
    Guid? UserId { get; }

    IPAddress? IpAddress { get; }
}
