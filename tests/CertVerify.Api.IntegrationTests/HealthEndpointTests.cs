using System.Net;
using CertVerify.Api.IntegrationTests.Support;

namespace CertVerify.Api.IntegrationTests;

public class HealthEndpointTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await api.CreateHttpsClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
