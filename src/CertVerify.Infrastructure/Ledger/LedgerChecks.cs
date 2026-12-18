using System.Data;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Ledger;

internal sealed class LedgerChecks(CertVerifyDbContext db, TimeProvider clock) : ILedgerChecks
{
    public async Task<LedgerCheck> RunAsync(Guid? checkedById, CancellationToken cancellationToken = default)
    {
        var checkedAt = clock.GetUtcNow();
        var chain = await VerifyAsync(cancellationToken);
        var check = new LedgerCheck
        {
            CheckedAt = checkedAt,
            EntriesChecked = chain.EntriesChecked,
            LastEntryHash = chain.LastEntryHash,
            BrokenSequence = chain.BrokenSequence,
            Problem = chain.Problem,
            CheckedById = checkedById,
        };
        db.LedgerChecks.Add(check);
        await db.SaveChangesAsync(cancellationToken);
        return check;
    }

    public Task<LedgerCheck?> LatestAsync(CancellationToken cancellationToken = default) =>
        db.LedgerChecks.AsNoTracking().OrderByDescending(c => c.Id).FirstOrDefaultAsync(cancellationToken);

    private async Task<LedgerChainVerifier> VerifyAsync(CancellationToken cancellationToken)
    {
        // Repeatable read: every query sees the same moment, so an approval saved meanwhile is not taken for a broken chain.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var known = await db.LedgerChecks.AsNoTracking()
            .Where(c => c.Problem == null && c.EntriesChecked > 0)
            .OrderByDescending(c => c.EntriesChecked)
            .FirstOrDefaultAsync(cancellationToken);
        var chain = new LedgerChainVerifier(known?.EntriesChecked ?? 0, known?.LastEntryHash);

        var rows =
            from entry in db.LedgerEntries.AsNoTracking()
            join c in db.Certificates on entry.CertificateId equals c.Id into matches
            from c in matches.DefaultIfEmpty()
            orderby entry.Sequence
            select new { Entry = entry, Certificate = c == null ? null : new LedgerCertificate(c.CertificateNo, c.CanonicalHash, c.Status) };
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            if (!chain.Accept(row.Entry, row.Certificate))
            {
                return chain;
            }
        }

        var certificateWithoutEntry = await db.Certificates.AnyAsync(
            c => (c.Status >= CertificateStatus.Issued && !db.LedgerEntries.Any(e => e.CertificateId == c.Id && e.EventType == LedgerEventType.Issued))
                || (c.Status == CertificateStatus.Revoked && !db.LedgerEntries.Any(e => e.CertificateId == c.Id && e.EventType == LedgerEventType.Revoked)),
            cancellationToken);
        chain.Finish(certificateWithoutEntry);
        return chain;
    }
}
