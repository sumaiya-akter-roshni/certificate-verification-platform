using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CertVerify.Api.IntegrationTests;

public class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        // /health does not open the database, so any connection string will do.
        var client = factory
            .WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:CertVerify", "Host=localhost;Database=unused"))
            .CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
