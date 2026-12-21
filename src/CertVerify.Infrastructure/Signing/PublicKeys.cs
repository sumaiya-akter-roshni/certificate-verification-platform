using System.Security.Cryptography;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CertVerify.Infrastructure.Signing;

internal sealed class PublicKeys(CertVerifyDbContext db, LocalSigningKey ownKey, IOptions<SigningOptions> options, ILogger<PublicKeys> logger) : IPublicKeys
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
        var fingerprint = Fingerprint(key);
        if (fingerprint == ownKey.Fingerprint || options.Value.TrustedFingerprints.Contains(fingerprint, StringComparer.OrdinalIgnoreCase))
        {
            return key;
        }

        logger.LogCritical("Key {Kid} is in the database, but its fingerprint {Fingerprint} is not trusted (Signing:TrustedFingerprints).", kid, fingerprint);
        key.Dispose();
        return null;
    }

    public static string Fingerprint(ECDsa key) => Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));
}
