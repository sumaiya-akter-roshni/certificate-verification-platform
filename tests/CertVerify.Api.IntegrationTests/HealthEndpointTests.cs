using System.Net;
using CertVerify.Api.IntegrationTests.Support;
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

    // One bad mapping would otherwise only show when its endpoint is called.
    [Fact]
    public void Every_AutoMapper_mapping_of_the_running_app_is_complete() =>
        api.Services.GetRequiredService<AutoMapper.IConfigurationProvider>().AssertConfigurationIsValid();
}
