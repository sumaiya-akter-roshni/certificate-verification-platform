using CertVerify.Application.PublicVerify;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Infrastructure.Persistence;

namespace CertVerify.Infrastructure.PublicVerify;

internal sealed class VerificationLogWriter(CertVerifyDbContext db) : IVerificationLog
{
    public async Task WriteAsync(VerificationLog entry, CancellationToken cancellationToken = default)
    {
        db.VerificationLogs.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }
}
