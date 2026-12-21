using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using CertVerify.Verification;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>FR-SIGN-07: anyone can get the Board's public keys and check a QR code without asking the API.</summary>
public class PublishedKeysTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Address = "/.well-known/certificate-keys";

    private async Task AddKeyAsync(ECDsa key, string kid, SigningKeyStatus status) => await api.TamperAsync(async db =>
    {
        db.SigningKeys.Add(new SigningKey
        {
            Id = Guid.NewGuid(),
            Kid = kid,
            PublicKeyPem = key.ExportSubjectPublicKeyInfoPem(),
            KeyVaultKeyRef = "local",
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow,
            RetiredAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    });

    private static string Fingerprint(ECDsa key) => Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));

    [Fact]
    public async Task A_QR_code_can_be_checked_with_the_published_key_alone()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        await approver.ApproveAsync(id);
        var jws = (await api.QrTextAsync(id)).Split('#')[1];
        using var anyone = api.CreateHttpsClient();

        var response = await anyone.GetAsync(Address);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((true, TimeSpan.FromHours(1)), (response.Headers.CacheControl!.Public, response.Headers.CacheControl.MaxAge));
        var set = new JsonWebKeySet(await response.Content.ReadAsStringAsync());
        var key = Assert.Single(set.Keys, k => k.Kid == ApiFactory.CertificateKid);
        Assert.Equal(("EC", "P-256", "sig", "ES256"), (key.Kty, key.Crv, key.Use, key.Alg));
        using var publicKey = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = Base64UrlEncoder.DecodeBytes(key.X), Y = Base64UrlEncoder.DecodeBytes(key.Y) },
        });
        Assert.Equal(SignatureCheck.Valid, CertificateJws.Verify(jws, kid => kid == key.Kid ? publicKey : null).Result);
    }

    [Fact]
    public async Task Only_trusted_keys_are_published_and_never_a_private_part()
    {
        using var retired = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var compromised = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var strangers = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await AddKeyAsync(retired, "deb-2018-01", SigningKeyStatus.Retired);
        await AddKeyAsync(compromised, "deb-2018-02", SigningKeyStatus.Compromised);
        await AddKeyAsync(strangers, "deb-2018-03", SigningKeyStatus.Retired);

        // Also with the web pages, whose "not found" page must not answer instead.
        var root = Directory.CreateTempSubdirectory("certverify-keys-");
        await File.WriteAllTextAsync(Path.Combine(root.FullName, "index.html"), "<title>Home</title>");
        await File.WriteAllTextAsync(Path.Combine(root.FullName, "404.html"), "<title>Unknown</title>");
        try
        {
            await using var app = api.WithWebHostBuilder(web => web
                .UseWebRoot(root.FullName)
                .UseSetting("Signing:TrustedFingerprints", $"{Fingerprint(retired)},{Fingerprint(compromised)}"));
            using var client = api.CreateHttpsClient(app);

            var body = await client.GetFromJsonAsync<JsonElement>(Address);

            var keys = body.GetProperty("keys").EnumerateArray().ToList();
            Assert.Equal(["deb-2018-01", ApiFactory.CertificateKid], keys.Select(k => k.GetProperty("kid").GetString()).Order());
            Assert.All(keys, k => Assert.Equal(["alg", "crv", "kid", "kty", "use", "x", "y"], k.EnumerateObject().Select(p => p.Name).Order()));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
