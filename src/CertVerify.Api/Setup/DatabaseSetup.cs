using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.Setup;

/// <summary>
/// "CertVerify.Api setup-database": brings the tables up to date, creates the first staff accounts and stops;
/// with Seed:DemoCertificates it also adds made-up certificates for a test site.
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
        if (app.Configuration.GetValue<bool>(DemoCertificates.Setting))
        {
            await app.AddDemoCertificatesAsync();
        }

        app.Logger.LogInformation("The database is ready.");
    }

    private static async Task AddDemoCertificatesAsync(this WebApplication app)
    {
        var added = await DemoCertificates.AddAsync(app.Services);
        if (added.Count == 0)
        {
            app.Logger.LogInformation("The demo certificates are there already.");
        }

        foreach (var certificate in added)
        {
            app.Logger.LogInformation(
                "Demo certificate {CertificateNo}, registration {RegistrationNo}, {Student}: {Status}",
                certificate.CertificateNo ?? "(no number yet)", certificate.RegistrationNo, certificate.StudentName, certificate.Status);
        }
    }
}
