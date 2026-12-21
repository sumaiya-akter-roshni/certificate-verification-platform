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

    public async Task<IReadOnlyList<TrustedKey>> ListTrustedAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.SigningKeys.AsNoTracking()
            .Where(k => k.Status != SigningKeyStatus.Compromised)
            .OrderBy(k => k.Kid)
            .Select(k => new { k.Kid, k.PublicKeyPem })
            .ToListAsync(cancellationToken);
        var keys = new List<TrustedKey>(rows.Count);
        foreach (var row in rows)
        {
            using var key = trustedKeys.Import(row.PublicKeyPem);
            if (key?.ExportParameters(includePrivateParameters: false).Q is { X: { } x, Y: { } y })
            {
                keys.Add(new TrustedKey(row.Kid, x, y));
            }
        }
        return keys;
    }
}
