using System.Net;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Tests.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests;

public class HealthEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await api.CreateHttpsClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>NFR-REL-03: "Healthy" while nothing works would hide the problem from whoever watches the site.</summary>
    [Fact]
    public async Task Health_fails_while_the_database_is_down_and_works_again_after()
    {
        await using var own = new ApiFactory();
        await own.InitializeAsync();
        using var client = own.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        var server = new SqlConnectionStringBuilder(own.Database.Owner) { InitialCatalog = "master" }.ConnectionString;

        await TestSqlServer.ExecuteAsync(server, $"ALTER DATABASE {own.Database.Name} SET OFFLINE WITH ROLLBACK IMMEDIATE");
        var down = await client.GetAsync("/health");
        await TestSqlServer.ExecuteAsync(server, $"ALTER DATABASE {own.Database.Name} SET ONLINE");
        // After a failed login the connection pool waits a few seconds before it tries again.
        var up = await client.GetAsync("/health");
        for (var i = 0; i < 30 && !up.IsSuccessStatusCode; i++)
        {
            await Task.Delay(500);
            up = await client.GetAsync("/health");
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Equal("Unhealthy", await down.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, up.StatusCode);
    }

    // One bad mapping would otherwise only show when its endpoint is called.
    [Fact]
    public void Every_AutoMapper_mapping_of_the_running_app_is_complete() =>
        api.Services.GetRequiredService<AutoMapper.IConfigurationProvider>().AssertConfigurationIsValid();
}
