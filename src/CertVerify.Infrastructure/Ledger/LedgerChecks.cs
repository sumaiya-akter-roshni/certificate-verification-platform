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
        Checks().OrderByDescending(c => c.Id).FirstOrDefaultAsync(cancellationToken);

    public Task<LedgerCheck?> LatestHealthyAsync(CancellationToken cancellationToken = default) =>
        Checks().Where(c => c.Problem == null && c.EntriesChecked > 0).OrderByDescending(c => c.Id).FirstOrDefaultAsync(cancellationToken);

    public Task<byte[]?> FindEntryHashAsync(long sequence, CancellationToken cancellationToken = default) =>
        db.LedgerEntries.AsNoTracking().Where(e => e.Sequence == sequence).Select(e => (byte[]?)e.EntryHash).SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// The application may add checks, so a stolen database login could add one that says "healthy" until 2036.
    /// A check from the future is never real.
    /// </summary>
    private IQueryable<LedgerCheck> Checks()
    {
        var now = clock.GetUtcNow();
        return db.LedgerChecks.AsNoTracking().Where(c => c.CheckedAt <= now);
    }

    /// <summary>Snapshot: every query sees the same moment, so an approval saved meanwhile is not taken for a broken chain.</summary>
    private async Task<LedgerChainVerifier> VerifyAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);
            return await ReadChainAsync(cancellationToken);
        }
        finally
        {
            // SQL Server keeps the level on the connection after the transaction, and the pool gives it to the next request.
            // A connection that broke is not used again, and trying here would hide the error that broke it.
            if (db.Database.GetDbConnection().State == ConnectionState.Open)
            {
                await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL READ COMMITTED", CancellationToken.None);
            }
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task<LedgerChainVerifier> ReadChainAsync(CancellationToken cancellationToken)
    {
        var known = await Checks()
            .Where(c => c.Problem == null && c.EntriesChecked > 0)
            .OrderByDescending(c => c.EntriesChecked)
            .FirstOrDefaultAsync(cancellationToken);
        var chain = new LedgerChainVerifier(known?.EntriesChecked ?? 0, known?.LastEntryHash);

        // Read-only and one row at a time, so a long ledger does not fill the memory.
        var rows =
            from entry in db.LedgerEntries.AsNoTracking()
            join c in db.Certificates.AsNoTracking() on entry.CertificateId equals c.Id into matches
            from c in matches.DefaultIfEmpty()
            join r in db.Revocations.AsNoTracking() on entry.CertificateId equals r.CertificateId into revocations
            from r in revocations.DefaultIfEmpty()
            orderby entry.Sequence
            select new { Entry = entry, Certificate = c, Revocation = r };
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            if (!chain.Accept(row.Entry, row.Certificate is null ? null : LedgerCertificate.From(row.Certificate, row.Revocation)))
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
