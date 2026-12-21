using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using CertVerify.Verification;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>Someone who can write to the database must not be able to sign certificates with a key of their own.</summary>
public class ForgedKeyTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string TrustedFingerprints = "Signing:TrustedFingerprints";

    [Fact]
    public async Task A_certificate_signed_with_a_key_added_to_the_database_is_Tampered()
    {
        using var ownKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var (token, jws) = await SignAgainAsync(ownKey, await AddKeyAsync(ownKey, "deb-2020-01"));

        Assert.Equal("Tampered", await VerifyTokenAsync(api, token));
        Assert.Equal("Tampered", await VerifyQrAsync(api, jws));
    }

    [Fact]
    public async Task A_certificate_signed_with_a_key_put_in_place_of_the_Boards_key_is_Tampered()
    {
        using var ownKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _ = api.Server; // the API registers the Board's key when it starts
        var boardKeyId = await api.QueryAsync(db => db.SigningKeys.Where(k => k.Kid == ApiFactory.CertificateKid).Select(k => k.Id).SingleAsync());
        var (token, jws) = await SignAgainAsync(ownKey, boardKeyId);
        await SetPublicKeyAsync(ownKey);
        try
        {
            Assert.Equal("Tampered", await VerifyTokenAsync(api, token));
            Assert.Equal("Tampered", await VerifyQrAsync(api, jws));
        }
        finally
        {
            await SetPublicKeyAsync(ApiFactory.CertificateKey);
        }

        Task SetPublicKeyAsync(ECDsa key) => api.TamperAsync(db => db.SigningKeys.Where(k => k.Id == boardKeyId)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.PublicKeyPem, key.ExportSubjectPublicKeyInfoPem())));
    }

    [Fact]
    public async Task An_older_key_named_in_the_settings_is_still_trusted()
    {
        using var olderKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var (token, jws) = await SignAgainAsync(olderKey, await AddKeyAsync(olderKey, "deb-2021-01"));
        var fingerprint = Convert.ToHexString(SHA256.HashData(olderKey.ExportSubjectPublicKeyInfo()));
        await using var app = api.WithWebHostBuilder(web => web.UseSetting(TrustedFingerprints, $"{new string('0', 64)}, {fingerprint}"));

        Assert.Equal("Authentic", await VerifyTokenAsync(app, token));
        Assert.Equal("Authentic", await VerifyQrAsync(app, jws));
    }

    [Fact]
    public async Task The_API_does_not_start_with_a_fingerprint_it_cannot_read()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseSetting(TrustedFingerprints, "deb-2021-01"));

        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains(TrustedFingerprints, error.ToString(), StringComparison.Ordinal);
    }

    private async Task<Guid> AddKeyAsync(ECDsa key, string kid)
    {
        var id = Guid.NewGuid();
        await api.TamperAsync(async db =>
        {
            db.SigningKeys.Add(new SigningKey
            {
                Id = id,
                Kid = kid,
                PublicKeyPem = key.ExportSubjectPublicKeyInfoPem(),
                KeyVaultKeyRef = "local",
                Status = SigningKeyStatus.Retired,
                CreatedAt = DateTimeOffset.UtcNow,
                RetiredAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    /// <summary>Changes the name on an issued certificate, then makes its hash, ledger entry and signature match again with the given key. Only the key can give it away.</summary>
    private async Task<(string Token, string Jws)> SignAgainAsync(ECDsa key, Guid keyId)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).EnsureSuccessStatusCode();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.StudentName, "Another Student")
            .SetProperty(c => c.SigningKeyId, keyId)));

        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
        await using var scope = api.Services.CreateAsyncScope();
        var record = (await scope.ServiceProvider.GetRequiredService<IIssuedRecordReader>().FindByTokenAsync(token, default))!;
        var canonical = SignedRecord.Canonical(record);
        var signingInput = CertificateJws.SigningInput(record.Kid!, canonical);
        var signature = key.SignHash(CertificateJws.Digest(signingInput), DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var hash = SHA256.HashData(canonical);
        await api.TamperLedgerAsync(async db =>
        {
            await db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.CanonicalHash, hash)
                .SetProperty(c => c.Signature, signature));
            var entry = await db.LedgerEntries.AsNoTracking().SingleAsync(e => e.CertificateId == id);
            var before = await db.LedgerEntries.AsNoTracking().SingleOrDefaultAsync(e => e.Sequence == entry.Sequence - 1);
            var entryHash = LedgerChain.Next(before, entry.EventType, id, entry.CertificateNo, hash, entry.CreatedAt).EntryHash;
            await db.LedgerEntries.Where(e => e.CertificateId == id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.PayloadHash, hash)
                .SetProperty(e => e.EntryHash, entryHash));
        });
        return (token, CertificateJws.Compact(signingInput, signature));
    }

    private async Task<string?> VerifyTokenAsync(WebApplicationFactory<Program> app, string token)
    {
        using var client = api.CreateHttpsClient(app);
        return await ResultAsync(await client.GetAsync($"/api/v1/public/verify/{token}"));
    }

    private async Task<string?> VerifyQrAsync(WebApplicationFactory<Program> app, string jws)
    {
        using var client = api.CreateHttpsClient(app);
        return await ResultAsync(await client.PostAsJsonAsync("/api/v1/public/verify/qr", new { payload = jws }));
    }

    private static async Task<string?> ResultAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result").GetString();
    }
}
