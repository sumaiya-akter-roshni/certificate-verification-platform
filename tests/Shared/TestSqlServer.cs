using CertVerify.Infrastructure.Persistence;
using DotNet.Testcontainers.Images;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace CertVerify.Tests.Shared;

/// <summary>
/// One real SQL Server in Docker for all tests of a test project; it stops when the tests end.
/// Every caller gets its own new database, so tests cannot disturb each other.
/// </summary>
public static class TestSqlServer
{
    private static readonly Lazy<Task<MsSqlContainer>> Server = new(StartAsync);
    private static int _counter;

    /// <summary>The server itself, for tests that run scripts on it.</summary>
    public static Task<MsSqlContainer> ContainerAsync() => Server.Value;

    /// <summary>Makes a database with all tables and returns the way in for its owner and for the application.</summary>
    public static async Task<TestDatabase> NewDatabaseAsync()
    {
        var name = $"certverify_{Interlocked.Increment(ref _counter)}";
        var container = await ContainerAsync();
        var server = new SqlConnectionStringBuilder(container.GetConnectionString());
        var password = server.Password;
        await ExecuteAsync(server.ConnectionString, $"CREATE DATABASE {name}; CREATE LOGIN {name}_app WITH PASSWORD = '{password}';");

        server.InitialCatalog = name;
        var owner = server.ConnectionString;
        await using (var db = CreateContext(owner))
        {
            await db.Database.MigrateAsync();
        }

        // As in a real installation, the application is not the owner of the database.
        await ExecuteAsync(owner, $"CREATE USER {name}_app FOR LOGIN {name}_app; ALTER ROLE certverify_app ADD MEMBER {name}_app;");
        server.UserID = $"{name}_app";
        return new TestDatabase(name, owner, server.ConnectionString);
    }

    public static CertVerifyDbContext CreateContext(string connectionString) =>
        new((DbContextOptions<CertVerifyDbContext>)new DbContextOptionsBuilder<CertVerifyDbContext>().UseCertVerifyDatabase(connectionString).Options);

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<MsSqlContainer> StartAsync()
    {
        // There is no version for ARM processors, so a Mac with an Apple chip must ask for the usual one.
        var image = new DockerImage("mcr.microsoft.com/mssql/server:2025-latest", new Platform("linux/amd64"));
        var container = new MsSqlBuilder(image).WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "2048").Build();
        await container.StartAsync();
        return container;
    }
}

public sealed record TestDatabase(string Name, string Owner, string Application);
