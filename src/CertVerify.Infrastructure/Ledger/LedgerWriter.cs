using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Ledger;

internal sealed class LedgerWriter(CertVerifyDbContext db, TimeProvider clock) : ILedgerWriter
{
    // Every append takes this lock and keeps it until its transaction ends, so appends happen one at a time.
    // sp_getapplock answers with a negative number, not with an error, when it did not get the lock.
    private const string TakeAppendLock = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'CertVerify.Ledger', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
        IF @result < 0 THROW 50010, 'The ledger is busy. Nothing was saved.', 1;
        """;
    private const int BusyError = 50010;

    public async Task<LedgerEntry> AppendAsync(LedgerEventType eventType, Guid certificateId, string certificateNo, byte[] payloadHash, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Ledger entries must be appended inside a transaction.");
        }

        try
        {
            await db.Database.ExecuteSqlRawAsync(TakeAppendLock, cancellationToken);
        }
        catch (SqlException e) when (e.Number == BusyError)
        {
            throw new LedgerBusyException(e);
        }

        var last = await db.LedgerEntries.AsNoTracking().OrderByDescending(e => e.Sequence).FirstOrDefaultAsync(cancellationToken);
        var entry = LedgerChain.Next(last, eventType, certificateId, certificateNo, payloadHash, clock.GetUtcNow());
        db.LedgerEntries.Add(entry);
        return entry;
    }
}
