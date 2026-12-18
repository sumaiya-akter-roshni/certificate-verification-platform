using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Application.PublicVerify;

/// <summary>Saves one verification attempt (for the dashboard and abuse checks).</summary>
public interface IVerificationLog
{
    Task WriteAsync(VerificationLog entry, CancellationToken cancellationToken = default);
}
