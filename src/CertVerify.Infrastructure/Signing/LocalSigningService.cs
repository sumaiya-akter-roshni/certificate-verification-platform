using System.Security.Cryptography;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Signing;

internal sealed class LocalSigningService(LocalSigningKey localKey, CertVerifyDbContext db) : ISigningService
{
    public async Task<ActiveSigningKey> GetActiveKeyAsync(CancellationToken cancellationToken = default)
    {
        var active = await db.SigningKeys.AsNoTracking()
            .Where(k => k.Status == SigningKeyStatus.Active)
            .Select(k => new ActiveSigningKey(k.Id, k.Kid))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new SigningUnavailableException("No signing key is active.");

        return active.Kid == localKey.Kid
            ? active
            : throw new SigningUnavailableException($"The active key is {active.Kid}, but this server holds {localKey.Kid}.");
    }

    public Task<byte[]> SignDigestAsync(ActiveSigningKey key, byte[] digest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Kid != localKey.Kid)
        {
            throw new SigningUnavailableException($"This server does not hold key {key.Kid}.");
        }

        return Task.FromResult(localKey.Key.SignHash(digest, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }
}
