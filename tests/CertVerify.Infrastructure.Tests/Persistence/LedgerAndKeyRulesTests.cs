using CertVerify.Domain.Ledger;
using CertVerify.Domain.Signing;
using CertVerify.Infrastructure.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CertVerify.Infrastructure.Tests.Persistence;

/// <summary>Rules R6 and R7 from the ERD, checked on a real database.</summary>
[Collection(PostgresCollection.Name)]
public class LedgerAndKeyRulesTests(PostgresFixture postgres)
{
    private const string AppRole = "certverify_app";

    [Fact]
    public async Task R6_ledger_entry_cannot_be_updated()
    {
        await using var db = postgres.CreateContext();
        var entry = await TestData.AddLedgerEntryAsync(db);

        var error = await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlAsync($"""UPDATE "LedgerEntries" SET "CertificateNo" = 'X' WHERE "Sequence" = {entry.Sequence}"""),
            DbAssert.RaisedByTrigger);
        Assert.Contains("cannot be changed or deleted", error.MessageText);
    }

    [Fact]
    public async Task R6_ledger_entry_cannot_be_deleted()
    {
        await using var db = postgres.CreateContext();
        var entry = await TestData.AddLedgerEntryAsync(db);

        await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlAsync($"""DELETE FROM "LedgerEntries" WHERE "Sequence" = {entry.Sequence}"""),
            DbAssert.RaisedByTrigger);
    }

    [Fact]
    public async Task R6_ledger_cannot_be_truncated()
    {
        await using var db = postgres.CreateContext();
        await TestData.AddLedgerEntryAsync(db);

        await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlRawAsync("""TRUNCATE "LedgerEntries" CASCADE"""),
            DbAssert.RaisedByTrigger);
    }

    [Fact]
    public async Task R6_app_role_can_read_and_add_ledger_rows_but_not_change_them()
    {
        await using var db = postgres.CreateContext();
        var entry = await TestData.AddLedgerEntryAsync(db);

        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await Execute(connection, $"SET LOCAL ROLE {AppRole}");

        await Execute(connection, $"""SELECT count(*) FROM "LedgerEntries" """);
        var error = await DbAssert.SqlFailsAsync(
            () => Execute(connection, $"""UPDATE "LedgerEntries" SET "CertificateNo" = 'X' WHERE "Sequence" = {entry.Sequence}"""),
            DbAssert.PermissionDenied);
        Assert.Contains("LedgerEntries", error.MessageText);
    }

    [Fact]
    public async Task R6_ledger_check_results_cannot_be_changed_or_deleted()
    {
        await using var db = postgres.CreateContext();
        db.LedgerChecks.Add(new LedgerCheck { CheckedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlRawAsync("""UPDATE "LedgerChecks" SET "EntriesChecked" = 9"""), DbAssert.RaisedByTrigger);
        await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlRawAsync("""DELETE FROM "LedgerChecks" """), DbAssert.RaisedByTrigger);
        await DbAssert.SqlFailsAsync(
            () => db.Database.ExecuteSqlRawAsync("""TRUNCATE "LedgerChecks" """), DbAssert.RaisedByTrigger);
    }

    [Fact]
    public async Task R6_app_role_can_insert_ledger_rows()
    {
        await using var db = postgres.CreateContext();
        var entry = await TestData.AddLedgerEntryAsync(db);
        var sequence = TestData.Next();

        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await Execute(connection, $"SET LOCAL ROLE {AppRole}");

        await Execute(connection, $"""
            INSERT INTO "LedgerEntries" ("Sequence", "EventType", "CertificateId", "CertificateNo", "PayloadHash", "PreviousHash", "EntryHash", "CreatedAt")
            VALUES ({sequence}, 2, '{entry.CertificateId}', '{entry.CertificateNo}', '\x01', '\x02', '\x{sequence:x8}', now())
            """);
    }

    [Fact]
    public async Task R7_only_one_signing_key_can_be_active()
    {
        await using var db = postgres.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.SigningKeys.Add(TestData.Key(SigningKeyStatus.Active));
        await db.SaveChangesAsync();

        db.SigningKeys.Add(TestData.Key(SigningKeyStatus.Active));

        var error = await DbAssert.SaveFailsAsync(db, DbAssert.UniqueViolation);
        Assert.Equal("IX_SigningKeys_OneActive", error.ConstraintName);
    }

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
