using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Ledger;

internal sealed class LedgerWriter(CertVerifyDbContext db, TimeProvider clock) : ILedgerWriter
{
    // Any fixed number: every append takes this transaction-level lock, so appends happen one at a time.
    private const long AppendLock = 0x4C45444745520001;

    public async Task<LedgerEntry> AppendAsync(LedgerEventType eventType, Guid certificateId, string certificateNo, byte[] payloadHash, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Ledger entries must be appended inside a transaction.");
        }

        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AppendLock})", cancellationToken);

        var last = await db.LedgerEntries.AsNoTracking()
            .OrderByDescending(e => e.Sequence)
            .Select(e => new { e.Sequence, e.EntryHash })
            .FirstOrDefaultAsync(cancellationToken);
        var previousHash = last?.EntryHash ?? LedgerChain.Genesis;

        var entry = new LedgerEntry
        {
            Sequence = (last?.Sequence ?? 0) + 1,
            EventType = eventType,
            CertificateId = certificateId,
            CertificateNo = certificateNo,
            PayloadHash = payloadHash,
            PreviousHash = previousHash,
            EntryHash = LedgerChain.EntryHash(payloadHash, previousHash),
            CreatedAt = clock.GetUtcNow(),
        };
        db.LedgerEntries.Add(entry);
        return entry;
    }
}
