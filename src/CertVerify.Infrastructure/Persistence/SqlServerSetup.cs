using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Persistence;

public static class SqlServerSetup
{
    /// <summary>
    /// The way every part, and every test, connects to the database. One row for each command: for four or more new
    /// rows EF Core sends a MERGE, and SQL Server takes that for a change, which it refuses in an append-only table.
    /// </summary>
    public static DbContextOptionsBuilder UseCertVerifyDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseSqlServer(connectionString, server => server.MaxBatchSize(1));
}
