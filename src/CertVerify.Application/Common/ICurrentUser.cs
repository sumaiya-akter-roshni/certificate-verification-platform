using System.Net;

namespace CertVerify.Application.Common;

/// <summary>Who is making the current request. Each host (API, Worker) gives its own implementation.</summary>
public interface ICurrentUser
{
    /// <summary>Null when nobody is logged in.</summary>
    Guid? UserId { get; }

    IPAddress? IpAddress { get; }
}
