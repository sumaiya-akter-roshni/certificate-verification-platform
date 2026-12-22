using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Signing;

internal sealed class SigningKeys(CertVerifyDbContext db, LocalSigningKey localKey, TrustedKeys trustedKeys) : ISigningKeys
{
    public ServerSigningKey ServerKey { get; } = new(localKey.Kid, TrustedKeys.Fingerprint(localKey.Key));

    public async Task<SigningKeyList> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.SigningKeys.AsNoTracking()
            .OrderByDescending(k => k.CreatedAt).ThenBy(k => k.Kid)
            .Select(k => new
            {
                k.Kid,
                k.Algorithm,
                k.Status,
                k.CreatedAt,
                k.RetiredAt,
                k.PublicKeyPem,
                Signed = db.Certificates.Count(c => c.SigningKeyId == k.Id),
            })
            .ToListAsync(cancellationToken);

        var keys = rows
            .Select(r => new SigningKeySummary(r.Kid, r.Algorithm, r.Status, r.CreatedAt, r.RetiredAt, r.Signed, IsTrusted(r.Status, r.PublicKeyPem)))
            .ToList();
        return new SigningKeyList(keys, ServerKey, rows.FirstOrDefault(r => r.Kid == localKey.Kid)?.Status);
    }

    // HOLDLOCK as well: a second rotation waits for this one, then finds its key active. The registration at start-up
    // does not take this lock; it runs before this server takes requests, and the host runs one server.
    public async Task<IReadOnlyList<SigningKey>> FindForRotationAsync(CancellationToken cancellationToken = default) =>
        await db.SigningKeys.FromSql($"SELECT * FROM SigningKeys WITH (UPDLOCK, HOLDLOCK)").ToListAsync(cancellationToken);

    public bool IsTrusted(SigningKey key) => IsTrusted(key.Status, key.PublicKeyPem);

    public SigningKey AddServerKey(DateTimeOffset now)
    {
        var key = new SigningKey
        {
            Id = Guid.NewGuid(),
            Kid = localKey.Kid,
            PublicKeyPem = localKey.PublicKeyPem,
            KeyVaultKeyRef = LocalSigningKey.StoreName,
            Status = SigningKeyStatus.Active,
            CreatedAt = now,
        };
        db.SigningKeys.Add(key);
        return key;
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    private bool IsTrusted(SigningKeyStatus status, string publicKeyPem)
    {
        if (status == SigningKeyStatus.Compromised)
        {
            return false;
        }

        using var key = trustedKeys.Import(publicKeyPem);
        return key is not null;
    }
}
