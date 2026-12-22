using System.Runtime.CompilerServices;

namespace CertVerify.Domain.Tests;

/// <summary>3-tier rule: an endpoint (tier 1) asks the Application layer (tier 2), never the database code (tier 3).</summary>
public class EndpointLayerTests
{
    // Only these start-up files connect the tiers: they register services, sign-in and the database set-up
    // (setup-database, with its first accounts and made-up certificates for a test site).
    private static readonly string[] StartUp = ["Program.cs", "ApiAuthentication.cs", "DatabaseSetup.cs", "StaffSeeder.cs", "DemoCertificates.cs"];

    [Fact]
    public void No_endpoint_uses_the_data_tier()
    {
        var files = Directory.GetFiles(ApiFolder(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("CertificateEndpoints.cs", StringComparison.Ordinal));

        var wrong = files
            .Where(f => !StartUp.Contains(Path.GetFileName(f)))
            .Where(f => File.ReadLines(f).Any(line => line.Contains("CertVerify.Infrastructure", StringComparison.Ordinal)
                || line.Contains("EntityFrameworkCore", StringComparison.Ordinal)))
            .Select(Path.GetFileName);

        Assert.Empty(wrong);
    }

    private static string ApiFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src", "CertVerify.Api");
}
