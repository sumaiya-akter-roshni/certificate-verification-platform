using System.Net.Http.Headers;

namespace CertVerify.Api.IntegrationTests.Support;

public static class StaffClient
{
    /// <summary>A client already signed in as a new user with the given role.</summary>
    public static async Task<(HttpClient Client, TestUser User)> SignedInAsync(this ApiFactory api, string role)
    {
        var user = await api.CreateUserAsync(role: role);
        var client = api.CreateHttpsClient();
        var (accessToken, _) = await client.SignInAsync(user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return (client, user);
    }
}
