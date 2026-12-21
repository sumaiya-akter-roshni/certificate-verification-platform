using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.Setup;

/// <summary>
/// "CertVerify.Api setup-database": brings the tables up to date, creates the first staff accounts and stops.
/// Deployment runs it before the API starts, as the database owner; the API itself logs in as a user that
/// cannot change tables. Safe to run again.
/// </summary>
internal static class DatabaseSetup
{
    private const string Command = "setup-database";

    public static bool IsRequested(string[] args) => args is [Command];

    public static async Task SetUpDatabaseAsync(this WebApplication app)
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CertVerifyDbContext>().Database.MigrateAsync();
        }
        await app.SeedStaffAsync();
        app.Logger.LogInformation("The database is ready.");
    }
}
