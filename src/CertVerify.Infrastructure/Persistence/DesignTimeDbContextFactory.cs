using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CertVerify.Infrastructure.Persistence;

/// <summary>
/// Used only by the dotnet-ef tool. Creating a migration does not connect to a database.
/// To update a database, pass --connection or set ConnectionStrings__CertVerify.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CertVerifyDbContext>
{
    private const string PlaceholderConnection = "Server=localhost;Database=certverify";

    public CertVerifyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__CertVerify")
            ?? PlaceholderConnection;

        var options = new DbContextOptionsBuilder<CertVerifyDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new CertVerifyDbContext(options);
    }
}
