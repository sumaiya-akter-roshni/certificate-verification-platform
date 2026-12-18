using System.Security.Cryptography;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Signing;

internal sealed class PublicKeys(CertVerifyDbContext db) : IPublicKeys
{
    public async Task<ECDsa?> FindTrustedAsync(string kid, CancellationToken cancellationToken = default)
    {
        var pem = await db.SigningKeys.AsNoTracking()
            .Where(k => k.Kid == kid && k.Status != SigningKeyStatus.Compromised)
            .Select(k => k.PublicKeyPem)
            .SingleOrDefaultAsync(cancellationToken);
        if (pem is null)
        {
            return null;
        }

        var key = ECDsa.Create();
        key.ImportFromPem(pem);
        return key;
    }
}
