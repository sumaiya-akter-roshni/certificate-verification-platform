using System.Security.Cryptography;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Signing;

internal sealed class PublicKeys(CertVerifyDbContext db, TrustedKeys trustedKeys) : IPublicKeys
{
    public async Task<ECDsa?> FindTrustedAsync(string kid, CancellationToken cancellationToken = default)
    {
        var pem = await db.SigningKeys.AsNoTracking()
            .Where(k => k.Kid == kid && k.Status != SigningKeyStatus.Compromised)
            .Select(k => k.PublicKeyPem)
            .SingleOrDefaultAsync(cancellationToken);
        return pem is null ? null : trustedKeys.Import(pem);
    }
}
