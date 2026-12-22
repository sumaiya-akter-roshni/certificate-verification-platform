using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Signing;

namespace CertVerify.Application.Signing;

public enum RotationStatus
{
    Done,
    Invalid,
    KidMismatch,
    AlreadyActive,
    UsedBefore,
    OldKeyNotTrusted,
}

public sealed record RotationResult(RotationStatus Status, SigningKeyList? Keys = null, string? Message = null);

/// <summary>
/// US-25: a Super Admin makes the key this server holds the active key; the old one is retired, signs nothing new, and
/// its certificates stay valid. The operator gives the server the new key and names the old one as trusted first
/// (docs/RUNBOOK.md); until this rotation, approvals fail, because the server holds a key that is not active.
/// </summary>
public sealed class RotateSigningKeyHandler(ISigningKeys keys, IAuditLog audit, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <param name="kid">The key ID of this server's key, typed again so that nobody rotates by mistake.</param>
    public async Task<RotationResult> HandleAsync(string? kid, CancellationToken cancellationToken = default)
    {
        var server = keys.ServerKey;
        if (string.IsNullOrWhiteSpace(kid))
        {
            return new(RotationStatus.Invalid, Message: "Type the key ID of the new key.");
        }

        if (kid.Trim() != server.Kid)
        {
            return new(RotationStatus.KidMismatch, Message: $"This server holds key {server.Kid}. Type that key ID to make it the active key.");
        }

        await using (var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            var all = await keys.FindForRotationAsync(cancellationToken);
            var own = all.SingleOrDefault(k => k.Kid == server.Kid);
            if (own is { Status: SigningKeyStatus.Active })
            {
                return new(RotationStatus.AlreadyActive, Message: $"Key {own.Kid} is the active key already.");
            }

            if (own is not null)
            {
                return new(RotationStatus.UsedBefore, Message: $"Key {own.Kid} was used before and is {own.Status}. A key is never made active again: give this server a new key.");
            }

            var active = all.SingleOrDefault(k => k.Status == SigningKeyStatus.Active);
            if (active is not null && !keys.IsTrusted(active))
            {
                return new(RotationStatus.OldKeyNotTrusted, Message:
                    $"This server does not trust key {active.Kid}, so every certificate it signed would show Tampered. " +
                    "Add its fingerprint to Signing:TrustedFingerprints and start the API again.");
            }

            var now = clock.GetUtcNow();
            if (active is not null)
            {
                active.Status = SigningKeyStatus.Retired;
                active.RetiredAt = now;

                // Saved before the new key is added: only one key may be active (IX_SigningKeys_OneActive).
                await keys.SaveAsync(cancellationToken);
            }

            var added = keys.AddServerKey(now);
            await audit.WriteAsync(
                new AuditEntry(AuditActions.KeyRotation, AuditEntities.SigningKey, added.Id.ToString(), new { from = active?.Kid, to = added.Kid }),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new(RotationStatus.Done, await keys.ListAsync(cancellationToken));
    }
}
