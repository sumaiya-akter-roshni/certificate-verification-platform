using System.Net;
using CertVerify.Application.Common;

namespace CertVerify.Worker;

/// <summary>Background jobs run as nobody: their audit rows have no user.</summary>
internal sealed class SystemUser : ICurrentUser
{
    public Guid? UserId => null;

    public IPAddress? IpAddress => null;
}
