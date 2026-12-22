using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CertVerify.Domain.Signing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>US-25: the signing keys as the Super Admin sees them, and a server that holds another key.</summary>
public static class KeyData
{
    public const string Keys = "/api/v1/signing-keys";

    public sealed record Key(string Kid, string Algorithm, string Status, DateTimeOffset CreatedAt, DateTimeOffset? RetiredAt, int CertificatesSigned, bool IsTrusted);

    public sealed record ServerKey(string Kid, string Fingerprint, string? Status);

    public sealed record KeyList(IReadOnlyList<Key> Keys, ServerKey ServerKey);

    public static async Task<KeyList> KeysAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<KeyList>(Keys))!;

    public static Task<HttpResponseMessage> RotateAsync(this HttpClient client, string? kid) =>
        client.PostAsJsonAsync($"{Keys}/rotate", new { kid });

    /// <summary>SHA-256 of the public key (DER, SubjectPublicKeyInfo), as openssl and the settings write it.</summary>
    public static string Fingerprint(ECDsa key) => Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));

    /// <summary>
    /// The API as it runs after the operator gave it a new key: not in Development, so it does not take over the
    /// active key by itself, and trusting the given older keys.
    /// </summary>
    public static WebApplicationFactory<Program> WithKey(this ApiFactory api, ECDsa key, string kid, params ECDsa[] trusted) =>
        api.WithWebHostBuilder(web => web
            .UseEnvironment("Production")
            .UseSetting("Signing:Kid", kid)
            .UseSetting("Signing:PrivateKeyPem", key.ExportPkcs8PrivateKeyPem())
            .UseSetting("Signing:TrustedFingerprints", string.Join(",", trusted.Select(Fingerprint))));

    /// <summary>A client of <paramref name="app"/>, signed in as a new user with the given role.</summary>
    public static async Task<HttpClient> SignedInAsync(this ApiFactory api, WebApplicationFactory<Program> app, string role)
    {
        var user = await api.CreateUserAsync(role: role);
        var client = api.CreateHttpsClient(app);
        var (accessToken, _) = await client.SignInAsync(user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>The key ID that signed a certificate, from the database.</summary>
    public static Task<string> SignedWithAsync(this ApiFactory api, Guid certificateId) => api.QueryAsync(db =>
        db.Certificates.Where(c => c.Id == certificateId)
            .Join(db.SigningKeys, c => c.SigningKeyId, k => k.Id, (_, k) => k.Kid)
            .SingleAsync());

    public static Task<SigningKeyStatus?> KeyStatusAsync(this ApiFactory api, string kid) => api.QueryAsync(db =>
        db.SigningKeys.Where(k => k.Kid == kid).Select(k => (SigningKeyStatus?)k.Status).SingleOrDefaultAsync());

    public static async Task<string> VerifyAsync(this HttpClient client, ApiFactory api, Guid certificateId)
    {
        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == certificateId).Select(c => c.VerificationToken!).SingleAsync());
        return (await client.GetFromJsonAsync<JsonElement>($"/api/v1/public/verify/{token}")).GetProperty("result").GetString()!;
    }
}
