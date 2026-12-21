using System.Data.Common;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CertVerify.Infrastructure.Signing;

/// <summary>
/// Makes sure the key this server signs with is in SigningKeys, so its public key can be published
/// and old certificates stay verifiable. If no key is active, this one becomes active. In Development
/// it also takes over from another active key; elsewhere changing the active key is a key rotation (Super Admin).
/// </summary>
public static class SigningKeyRegistration
{
    /// <summary>
    /// <see cref="RegisterSigningKeyAsync"/>, tried again while the database does not answer: on the free host it may
    /// still be waking up. If it never answers, the API starts anyway, so it can answer once the database is back.
    /// A key that does not match the registered one still stops the start.
    /// </summary>
    /// <param name="retries">How often to try again, after 2, 4, 8… seconds.</param>
    public static async Task RegisterSigningKeyWhenTheDatabaseAnswersAsync(this IServiceProvider services, int retries, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await services.RegisterSigningKeyAsync(cancellationToken);
                return;
            }
            catch (Exception error) when (IsDatabaseUnavailable(error))
            {
                var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SigningKeyRegistration));
                if (attempt >= retries)
                {
                    logger.LogError(error, "The database did not answer, so the signing key was not checked. A new key is registered at the next start.");
                    return;
                }

                var wait = TimeSpan.FromSeconds(2 << attempt);
                logger.LogWarning("The database did not answer. Trying again in {Wait}.", wait);
                await Task.Delay(wait, cancellationToken);
            }
        }
    }

    private static bool IsDatabaseUnavailable(Exception error) =>
        error is DbException or TimeoutException || error.InnerException is DbException or TimeoutException;

    public static async Task RegisterSigningKeyAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var localKey = provider.GetRequiredService<LocalSigningKey>();
        var db = provider.GetRequiredService<CertVerifyDbContext>();
        var environment = provider.GetRequiredService<IHostEnvironment>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SigningKeyRegistration));
        var now = provider.GetRequiredService<TimeProvider>().GetUtcNow();

        var existing = await db.SigningKeys.SingleOrDefaultAsync(k => k.Kid == localKey.Kid, cancellationToken);
        if (existing is not null && existing.PublicKeyPem != localKey.PublicKeyPem)
        {
            throw new InvalidOperationException($"Key ID {localKey.Kid} is already used by a different public key. Choose another Signing:Kid.");
        }

        await WarnAboutUntrustedKeysAsync(db, provider.GetRequiredService<TrustedKeys>(), logger, cancellationToken);

        var otherActive = await db.SigningKeys.Where(k => k.Status == SigningKeyStatus.Active && k.Kid != localKey.Kid).ToListAsync(cancellationToken);
        if (otherActive.Count > 0 && !environment.IsDevelopment())
        {
            if (existing is null)
            {
                logger.LogWarning("Signing key {Kid} is not registered because {Active} is active. Approvals fail until the key is rotated.", localKey.Kid, otherActive[0].Kid);
            }
            return;
        }

        // Retire and add together: a crash in between must not leave the Board with no active key.
        // The unique index on the active key stops a second server from making its own key active too.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var key in otherActive)
        {
            key.Status = SigningKeyStatus.Retired;
            key.RetiredAt = now;
        }
        await db.SaveChangesAsync(cancellationToken);

        if (existing is null)
        {
            db.SigningKeys.Add(new SigningKey
            {
                Id = Guid.NewGuid(),
                Kid = localKey.Kid,
                PublicKeyPem = localKey.PublicKeyPem,
                KeyVaultKeyRef = LocalSigningKey.StoreName,
                Status = SigningKeyStatus.Active,
                CreatedAt = now,
            });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Signing key {Kid} registered as active.", localKey.Kid);
        }
        else if (existing.Status != SigningKeyStatus.Active)
        {
            logger.LogWarning("Signing key {Kid} is {Status}; approvals fail until an active key is set.", localKey.Kid, existing.Status);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>After a key change, a forgotten setting would show every older certificate as Tampered.</summary>
    private static async Task WarnAboutUntrustedKeysAsync(CertVerifyDbContext db, TrustedKeys trustedKeys, ILogger logger, CancellationToken cancellationToken)
    {
        var keys = await db.SigningKeys.AsNoTracking()
            .Where(k => k.Status != SigningKeyStatus.Compromised)
            .Select(k => new { k.Kid, k.PublicKeyPem })
            .ToListAsync(cancellationToken);
        foreach (var key in keys)
        {
            using var trusted = trustedKeys.Import(key.PublicKeyPem);
            if (trusted is null)
            {
                logger.LogWarning(
                    "Signing key {Kid} is in the database but not trusted, so its certificates show Tampered. If it is an older key of the Board, add its fingerprint to Signing:TrustedFingerprints (docs/RUNBOOK.md). If nobody knows it, someone added it.",
                    key.Kid);
            }
        }
    }
}
