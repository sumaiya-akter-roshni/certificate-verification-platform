using System.Net;
using System.Net.Http.Json;
using CertVerify.Api.IntegrationTests.Support;
using Microsoft.AspNetCore.Hosting;

namespace CertVerify.Api.IntegrationTests.Security;

/// <summary>The pages stand on another host (Vercel), which passes the API calls on and tells the visitor's address.</summary>
public class PassedOnRequestsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Shared = "only-for-this-test-0123456789abcdef";

    [Theory]
    [InlineData(Shared, true)]
    [InlineData("wrong", false)]
    [InlineData(null, false)]
    public async Task A_visitor_address_is_believed_only_with_the_shared_secret(string? sent, bool isBelieved)
    {
        await using var app = api.WithWebHostBuilder(web =>
        {
            web.UseSetting("ReverseProxy:Secret", Shared);
            web.UseSetting("RateLimits:PublicPerMinute", "1");
        });
        var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(HttpStatusCode.OK, await VerifyAsync(client, "203.0.113.1", sent));
        var second = await VerifyAsync(client, "203.0.113.2", sent);

        // With one visit per minute and address, the second visitor passes only when the addresses are believed.
        Assert.Equal(isBelieved ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests, second);
        Assert.Equal(HttpStatusCode.TooManyRequests, await VerifyAsync(client, "203.0.113.1", sent));
    }

    private static async Task<HttpStatusCode> VerifyAsync(HttpClient client, string ip, string? secret)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/verify/number")
        {
            Content = JsonContent.Create(new { certificateNo = "DEB-2026-9999999", registrationNo = "1" }),
        };
        request.Headers.Add("X-Vercel-Forwarded-For", ip);
        if (secret is not null)
        {
            request.Headers.Add("X-Origin-Secret", secret);
        }
        return (await client.SendAsync(request)).StatusCode;
    }
}
