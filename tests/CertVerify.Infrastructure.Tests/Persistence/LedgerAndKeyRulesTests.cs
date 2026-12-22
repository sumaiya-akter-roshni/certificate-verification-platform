using CertVerify.Domain.Auditing;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Tests.Support;
using CertVerify.Tests.Shared;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Persistence;

/// <summary>Rules R6 and R7 from the ERD, checked on a real database.</summary>
[Collection(DatabaseCollection.Name)]
public class LedgerAndKeyRulesTests(DatabaseFixture database)
{
    [Theory]
    [InlineData("LedgerEntries", "CreatedAt = SYSDATETIMEOFFSET()")]
    [InlineData("LedgerChecks", "EntriesChecked = 9")]
    [InlineData("AuditLogs", "Action = 'X'")]
    [InlineData("MerkleRoots", "EntryCount = 9")]
    public async Task R6_ledger_and_audit_rows_cannot_be_changed_or_deleted_not_even_by_the_owner(string table, string change)
    {
        await using var db = database.CreateContext();
        await TestData.AddLedgerEntryAsync(db);
        db.LedgerChecks.Add(new LedgerCheck { CheckedAt = DateTimeOffset.UtcNow });
        db.AuditLogs.Add(new AuditLog { Action = "Test", EntityType = "Test", OccurredAt = DateTimeOffset.UtcNow });
        db.MerkleRoots.Add(new DailyMerkleRoot { Day = TestData.UniqueDay(), RootHash = new byte[32], FirstSequence = 1, LastSequence = 1, EntryCount = 1 });
        await db.SaveChangesAsync();

        await DbAssert.SqlFailsAsync(() => TestSqlServer.ExecuteAsync(database.OwnerConnectionString, $"UPDATE {table} SET {change}"), DbAssert.AppendOnly);
        await DbAssert.SqlFailsAsync(() => TestSqlServer.ExecuteAsync(database.OwnerConnectionString, $"DELETE FROM {table}"), DbAssert.AppendOnly);
        await Assert.ThrowsAnyAsync<Exception>(() => TestSqlServer.ExecuteAsync(database.OwnerConnectionString, $"TRUNCATE TABLE {table}"));
    }

    [Fact]
    public async Task R6_the_application_can_add_and_read_ledger_rows_but_not_switch_off_the_rules()
    {
        await using var app = TestSqlServer.CreateContext(database.AppConnectionString);

        var entry = await TestData.AddLedgerEntryAsync(app);

        Assert.True(await app.LedgerEntries.AnyAsync(e => e.Sequence == entry.Sequence));
        await Assert.ThrowsAnyAsync<Exception>(() => app.Database.ExecuteSqlRawAsync("DISABLE TRIGGER Certificates_GuardIssued ON Certificates"));
        await Assert.ThrowsAnyAsync<Exception>(() => app.Database.ExecuteSqlRawAsync("DROP TABLE LedgerChecks"));
        await DbAssert.SqlFailsAsync(() => app.Database.ExecuteSqlRawAsync("DELETE FROM __EFMigrationsHistory"), DbAssert.PermissionDenied);
    }

    /// <summary>For four rows or more EF uses MERGE, which SQL Server refuses for an append-only table.</summary>
    [Fact]
    public async Task R6_many_rows_can_be_added_in_one_save()
    {
        await using var app = TestSqlServer.CreateContext(database.AppConnectionString);
        var mark = Guid.NewGuid().ToString();
        app.AuditLogs.AddRange(Enumerable.Range(0, 60).Select(_ => new AuditLog { Action = "Test", EntityType = mark, OccurredAt = DateTimeOffset.UtcNow }));
        await app.SaveChangesAsync();
        app.LedgerChecks.AddRange(Enumerable.Range(0, 5).Select(_ => new LedgerCheck { CheckedAt = DateTimeOffset.UtcNow }));
        await app.SaveChangesAsync();

        Assert.Equal(60, await app.AuditLogs.CountAsync(a => a.EntityType == mark));
        Assert.All(app.AuditLogs.Local, a => Assert.True(a.Id > 0));
    }

    [Fact]
    public async Task R6_a_certificate_is_issued_once_in_the_ledger()
    {
        await using var db = database.CreateContext();
        var entry = await TestData.AddLedgerEntryAsync(db);
        db.LedgerEntries.Add(new LedgerEntry
        {
            Sequence = TestData.Next(),
            EventType = LedgerEventType.Issued,
            CertificateId = entry.CertificateId,
            CertificateNo = entry.CertificateNo,
            PayloadHash = Guid.NewGuid().ToByteArray(),
            PreviousHash = new byte[32],
            EntryHash = Guid.NewGuid().ToByteArray(),
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);

        Assert.Contains("IX_LedgerEntries_CertificateId_EventType", error.Message);
    }

    [Fact]
    public async Task R7_only_one_signing_key_can_be_active()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.SigningKeys.Add(TestData.Key(SigningKeyStatus.Active));
        await db.SaveChangesAsync();

        db.SigningKeys.Add(TestData.Key(SigningKeyStatus.Active));

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Contains("IX_SigningKeys_OneActive", error.Message);
    }
}
