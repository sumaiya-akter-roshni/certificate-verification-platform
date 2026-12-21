using System.Net;
using CertVerify.Api.IntegrationTests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;

namespace CertVerify.Api.IntegrationTests.Site;

/// <summary>On the free host the database can be slow to wake up. The API starts anyway and says so.</summary>
public class StartupTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_API_starts_when_the_database_does_not_answer()
    {
        // Nothing listens on port 1, so every connection is refused at once.
        var nowhere = new SqlConnectionStringBuilder { DataSource = "127.0.0.1,1", InitialCatalog = "None", ConnectTimeout = 1, Encrypt = false };
        await using var app = api.WithWebHostBuilder(web => web
            .UseSetting("ConnectionStrings:CertVerify", nowhere.ConnectionString)
            .UseSetting("Database:StartupRetries", "0"));

        var health = await api.CreateHttpsClient(app).GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
    }
}
