using CertVerify.Infrastructure.Persistence;
using CertVerify.Tests.Shared;

namespace CertVerify.Infrastructure.Tests.Support;

/// <summary>One real SQL Server database with all tables, shared by the tests of this project.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private TestDatabase _database = default!;

    /// <summary>The connection of the application's own, limited user.</summary>
    public string AppConnectionString => _database.Application;

    /// <summary>The connection of the owner, who made the tables.</summary>
    public string OwnerConnectionString => _database.Owner;

    public async Task InitializeAsync() => _database = await TestSqlServer.NewDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>As the owner of the database, so a refusal comes from a rule and not from missing rights.</summary>
    public CertVerifyDbContext CreateContext() => TestSqlServer.CreateContext(_database.Owner);
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
