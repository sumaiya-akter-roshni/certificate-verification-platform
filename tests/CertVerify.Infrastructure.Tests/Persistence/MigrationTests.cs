using CertVerify.Domain.Auditing;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CertVerify.Infrastructure.Tests.Persistence;

[Collection(DatabaseCollection.Name)]
public class MigrationTests(DatabaseFixture database)
{
    [Fact]
    public async Task Migrations_are_all_applied()
    {
        await using var db = database.CreateContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public void Model_has_no_changes_missing_from_the_migrations()
    {
        using var db = database.CreateContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Seed_data_has_the_four_roles_exams_and_institutions()
    {
        await using var db = database.CreateContext();

        var roles = await db.Roles.Select(r => r.Name).ToListAsync();

        Assert.Equal(StaffRoles.All.Order(), roles.Order()!);
        Assert.Equal(6, await db.Exams.CountAsync());
        Assert.True(await db.Institutions.CountAsync() >= 4);
    }

    /// <summary>The append-only tables are written by hand in DatabaseScripts, so EF Core cannot notice a difference itself.</summary>
    [Fact]
    public async Task The_real_tables_have_exactly_the_columns_and_indexes_of_the_model()
    {
        await using var db = database.CreateContext();

        var real = await db.Database.SqlQueryRaw<string>("""
            SELECT CONCAT(t.name, '.', c.name, ' ', y.name,
                CASE WHEN y.name IN ('nvarchar', 'varbinary') THEN CONCAT('(', CASE c.max_length WHEN -1 THEN 'max' ELSE CAST(c.max_length / CASE y.name WHEN 'nvarchar' THEN 2 ELSE 1 END AS varchar(9)) END, ')') END,
                CASE c.is_nullable WHEN 1 THEN ' null' END) AS Value
            FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id JOIN sys.types y ON y.user_type_id = c.user_type_id
            WHERE t.ledger_type = 3 AND c.is_hidden = 0
            UNION ALL
            SELECT CONCAT(t.name, '.', i.name) FROM sys.tables t JOIN sys.indexes i ON i.object_id = t.object_id WHERE t.ledger_type = 3 AND i.name IS NOT NULL
            """).ToListAsync();

        var appendOnly = new[] { typeof(LedgerEntry), typeof(LedgerCheck), typeof(AuditLog), typeof(DailyMerkleRoot) };
        var expected = appendOnly.Select(t => db.GetService<IDesignTimeModel>().Model.FindEntityType(t)!).SelectMany(e =>
            e.GetProperties().Select(p => $"{e.GetTableName()}.{p.GetColumnName()} {p.GetColumnType()}{(p.IsColumnNullable() ? " null" : "")}")
                .Concat(e.GetIndexes().Select(i => $"{e.GetTableName()}.{i.GetDatabaseName()}"))
                .Append($"{e.GetTableName()}.{e.FindPrimaryKey()!.GetName()}"));
        Assert.Equal(expected.Order(), real.Order());
    }
}
