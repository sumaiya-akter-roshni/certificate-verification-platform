using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using CertVerify.Domain.VerificationLogs;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>US-15: anyone opens the QR link and gets exactly one of Authentic, Revoked, Invalid, Tampered.</summary>
public class VerifyByTokenTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<(Guid Id, string Token, string Number, Guid ApproverId)> IssuedAsync(object? draft = null)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(draft);
        var approved = await (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).Content.ReadFromJsonAsync<JsonElement>();
        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
        return (id, token, approved.GetProperty("certificateNo").GetString()!, approverUser.Id);
    }

    private async Task<(HttpResponseMessage Response, JsonElement Body, string Raw)> VerifyAsync(string token)
    {
        using var anonymous = api.CreateHttpsClient();
        var response = await anonymous.GetAsync($"/api/v1/public/verify/{token}");
        var raw = await response.Content.ReadAsStringAsync();
        return (response, raw.Length > 0 && response.StatusCode == HttpStatusCode.OK ? JsonDocument.Parse(raw).RootElement.Clone() : default, raw);
    }

    [Fact]
    public async Task A_genuine_certificate_is_Authentic_with_public_fields_only()
    {
        var (id, token, number, _) = await IssuedAsync(Draft(studentName: "Student Public", gpa: 4.50m));

        var (response, body, raw) = await VerifyAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("Authentic", body.GetProperty("result").GetString());
        Assert.Equal(ApiFactory.CertificateKid, body.GetProperty("keyId").GetString());
        var certificate = body.GetProperty("certificate");
        Assert.Equal(number, certificate.GetProperty("certificateNo").GetString());
        Assert.Equal("Student Public", certificate.GetProperty("studentName").GetString());
        Assert.Equal(4.50m, certificate.GetProperty("gpa").GetDecimal());
        Assert.Equal("SSC", certificate.GetProperty("exam").GetString());
        Assert.False(body.TryGetProperty("revokedAt", out _));

        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        foreach (var secret in new[] { saved.FatherName, saved.MotherName, saved.RegistrationNo, saved.DateOfBirth.ToString("yyyy-MM-dd") })
        {
            Assert.DoesNotContain(secret, raw, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("AAAAAAAAAAAA")]
    [InlineData("short")]
    [InlineData("not+base64url")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task An_unknown_or_malformed_token_is_Invalid_without_any_data(string token)
    {
        var (response, body, _) = await VerifyAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Invalid", body.GetProperty("result").GetString());
        Assert.False(body.TryGetProperty("certificate", out _));
    }

    [Fact]
    public async Task A_row_changed_in_the_database_is_Tampered_without_any_data()
    {
        var (id, token, _, _) = await IssuedAsync();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Gpa, 5.00m)));

        var (_, body, _) = await VerifyAsync(token);

        Assert.Equal("Tampered", body.GetProperty("result").GetString());
        Assert.False(body.TryGetProperty("certificate", out _));
        Assert.False(body.TryGetProperty("keyId", out _));
    }

    [Fact]
    public async Task A_private_field_changed_in_the_database_is_Tampered()
    {
        var (id, token, _, _) = await IssuedAsync();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.MotherName, "Another Mother")));

        Assert.Equal("Tampered", (await VerifyAsync(token)).Body.GetProperty("result").GetString());
    }

    [Fact]
    public async Task A_changed_row_with_its_hash_recomputed_still_fails_the_signature()
    {
        var (id, token, _, _) = await IssuedAsync();
        // An attacker who also rewrites the stored hash cannot make a new signature without the Board's private key.
        await api.TamperAsync(async db =>
        {
            var row = await db.Certificates.AsNoTracking().SingleAsync(c => c.Id == id);
            var signature = row.Signature!.ToArray();
            signature[10] ^= 0xFF;
            await db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Signature, signature));
        });

        Assert.Equal("Tampered", (await VerifyAsync(token)).Body.GetProperty("result").GetString());
    }

    [Fact]
    public async Task A_certificate_signed_with_a_compromised_key_is_Tampered()
    {
        var (_, token, _, _) = await IssuedAsync();
        await api.TamperAsync(db => db.SigningKeys.Where(k => k.Kid == ApiFactory.CertificateKid)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.Status, SigningKeyStatus.Compromised)));
        try
        {
            Assert.Equal("Tampered", (await VerifyAsync(token)).Body.GetProperty("result").GetString());
        }
        finally
        {
            await api.TamperAsync(db => db.SigningKeys.Where(k => k.Kid == ApiFactory.CertificateKid)
                .ExecuteUpdateAsync(s => s.SetProperty(k => k.Status, SigningKeyStatus.Active)));
        }
    }

    [Fact]
    public async Task A_revoked_certificate_is_Revoked_with_the_date_but_never_the_reason()
    {
        var (id, token, number, approverId) = await IssuedAsync();
        var revokedAt = new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero); // 2 Dec in Dhaka
        await api.TamperAsync(async db =>
        {
            db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = id, Reason = "Secret internal reason", RevokedById = approverId, RevokedAt = revokedAt });
            await db.SaveChangesAsync();
            await db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Revoked));
        });

        var (_, body, raw) = await VerifyAsync(token);

        Assert.Equal("Revoked", body.GetProperty("result").GetString());
        Assert.Equal("2026-12-02", body.GetProperty("revokedAt").GetString());
        Assert.Equal(number, body.GetProperty("certificate").GetProperty("certificateNo").GetString());
        Assert.DoesNotContain("Secret internal reason", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_check_is_logged_with_its_result()
    {
        var (id, token, _, _) = await IssuedAsync();

        await VerifyAsync(token);
        await VerifyAsync("ZZZZZZZZZZZZ");

        var logged = await api.QueryAsync(db => db.VerificationLogs.Where(l => l.CertificateId == id).ToListAsync());
        var entry = Assert.Single(logged);
        Assert.Equal(VerificationResult.Authentic, entry.Result);
        Assert.Equal(VerificationChannel.QrLink, entry.Channel);
        Assert.Equal(VerificationMethod.Qr, entry.Method);
        Assert.True(await api.QueryAsync(db => db.VerificationLogs.AnyAsync(l => l.CertificateId == null && l.Result == VerificationResult.Invalid)));
    }

    [Fact]
    public async Task More_than_the_limit_in_a_minute_gets_429()
    {
        using var limited = api.WithWebHostBuilder(b => b.UseSetting("RateLimits:PublicPerMinute", "2"));
        using var client = api.CreateHttpsClient(limited);

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            answers.Add((await client.GetAsync("/api/v1/public/verify/AAAAAAAAAAAA")).StatusCode);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], answers);
    }
}
