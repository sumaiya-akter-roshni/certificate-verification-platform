using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CertVerify.Infrastructure.Persistence;

/// <summary>
/// Used only by the dotnet-ef tool. Creating a migration does not connect to a database.
/// To update a database, pass --connection or set ConnectionStrings__CertVerify.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CertVerifyDbContext>
{
    private const string PlaceholderConnection = "Host=localhost;Port=5432;Database=certverify";

    public CertVerifyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__CertVerify")
            ?? PlaceholderConnection;

        var options = new DbContextOptionsBuilder<CertVerifyDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new CertVerifyDbContext(options);
    }
}
