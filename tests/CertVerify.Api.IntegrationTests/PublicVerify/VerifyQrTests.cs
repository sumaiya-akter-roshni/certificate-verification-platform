using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>US-17: the QR's signed payload is checked, so a change inside the QR or in the database shows Tampered.</summary>
public class VerifyQrTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record Issued(Guid Id, string Number, string QrText, Guid ApproverId)
    {
        public string Jws => QrText[(QrText.IndexOf('#') + 1)..];
    }

    private async Task<Issued> IssuedAsync(object? draft = null)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(draft);
        var approved = await (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).Content.ReadFromJsonAsync<JsonElement>();

        await using var scope = api.Services.CreateAsyncScope();
        var document = await scope.ServiceProvider.GetRequiredService<GetCertificateDocumentHandler>().HandleAsync(id, DocumentFile.Qr);
        return new Issued(id, approved.GetProperty("certificateNo").GetString()!, document.Document!.QrContent, approverUser.Id);
    }

    private async Task<JsonElement> VerifyAsync(object body)
    {
        using var anonymous = api.CreateHttpsClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/public/verify/qr", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string Result(JsonElement answer) => answer.GetProperty("result").GetString()!;

    /// <summary>The JWS with one payload field set to a new value; header and signature kept, as an editor would.</summary>
    private static string WithField(string jws, string field, JsonNode value)
    {
        var parts = jws.Split('.');
        var payload = JsonNode.Parse(Base64Url.DecodeFromChars(parts[1]))!.AsObject();
        payload[field] = value;
        return $"{parts[0]}.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payload.ToJsonString()))}.{parts[2]}";
    }

    [Fact]
    public async Task The_whole_QR_link_is_Authentic_and_logged_as_a_web_QR_check()
    {
        var issued = await IssuedAsync(Draft(studentName: "Student Qr Check"));

        var answer = await VerifyAsync(new { payload = issued.QrText });

        Assert.Equal("Authentic", Result(answer));
        Assert.Equal(issued.Number, answer.GetProperty("certificate").GetProperty("certificateNo").GetString());
        Assert.Equal("Student Qr Check", answer.GetProperty("certificate").GetProperty("studentName").GetString());
        var entry = await api.QueryAsync(db => db.VerificationLogs.SingleAsync(l => l.CertificateId == issued.Id));
        Assert.Equal(VerificationChannel.Web, entry.Channel);
        Assert.Equal(VerificationMethod.Qr, entry.Method);
    }

    [Fact]
    public async Task The_JWS_alone_from_the_mobile_app_is_Authentic_and_logged_as_mobile()
    {
        var issued = await IssuedAsync();

        var answer = await VerifyAsync(new { payload = issued.Jws, channel = "mobile" });

        Assert.Equal("Authentic", Result(answer));
        var entry = await api.QueryAsync(db => db.VerificationLogs.SingleAsync(l => l.CertificateId == issued.Id));
        Assert.Equal(VerificationChannel.Mobile, entry.Channel);
    }

    [Theory]
    [InlineData("name", "\"Someone Else\"")]
    [InlineData("gpa", "\"5.00\"")]
    [InlineData("year", "2020")]
    [InlineData("grp", "\"Humanities\"")]
    [InlineData("no", "\"DEB-2026-9999999\"")]
    [InlineData("pd", "\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"")]
    public async Task Changing_any_field_inside_the_QR_is_Tampered_without_any_data(string field, string json)
    {
        var issued = await IssuedAsync();

        var answer = await VerifyAsync(new { payload = WithField(issued.Jws, field, JsonNode.Parse(json)!) });

        Assert.Equal("Tampered", Result(answer));
        Assert.False(answer.TryGetProperty("certificate", out _));
    }

    [Fact]
    public async Task A_changed_signature_is_Tampered()
    {
        var issued = await IssuedAsync();
        var parts = issued.Jws.Split('.');
        var signature = Base64Url.DecodeFromChars(parts[2]);
        signature[10] ^= 0x01;

        var answer = await VerifyAsync(new { payload = $"{parts[0]}.{parts[1]}.{Base64Url.EncodeToString(signature)}" });

        Assert.Equal("Tampered", Result(answer));
    }

    [Theory]
    [InlineData(ApiFactory.CertificateKid)]
    [InlineData("deb-forged-01")]
    public async Task A_QR_signed_with_any_other_key_is_Tampered(string kid)
    {
        var issued = await IssuedAsync();
        var payload = Base64Url.DecodeFromChars(issued.Jws.Split('.')[1]);
        using var forger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var input = CertificateJws.SigningInput(kid, payload);
        var signature = forger.SignHash(SHA256.HashData(Encoding.ASCII.GetBytes(input)), DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        var answer = await VerifyAsync(new { payload = CertificateJws.Compact(input, signature) });

        Assert.Equal("Tampered", Result(answer));
    }

    [Fact]
    public async Task A_genuine_QR_whose_database_row_was_changed_is_Tampered()
    {
        var issued = await IssuedAsync();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == issued.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.StudentName, "Changed In Db")));

        var answer = await VerifyAsync(new { payload = issued.QrText });

        Assert.Equal("Tampered", Result(answer));
        var entry = await api.QueryAsync(db => db.VerificationLogs.SingleAsync(l => l.CertificateId == issued.Id));
        Assert.Equal(VerificationResult.Tampered, entry.Result);
    }

    [Fact]
    public async Task A_revoked_certificate_is_Revoked()
    {
        var issued = await IssuedAsync();
        await api.TamperAsync(async db =>
        {
            db.Revocations.Add(new Revocation { Id = Guid.NewGuid(), CertificateId = issued.Id, Reason = "Reason", RevokedById = issued.ApproverId, RevokedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            await db.Certificates.Where(c => c.Id == issued.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Revoked));
        });

        Assert.Equal("Revoked", Result(await VerifyAsync(new { payload = issued.QrText })));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("https://verify.example/v/AAAAAAAAAAAA")]
    [InlineData("a.b.c")]
    [InlineData("eyJhbGciOiJFUzI1NiJ9.e30.AAAA")]
    public async Task Unreadable_QR_text_is_Invalid(string text)
    {
        Assert.Equal("Invalid", Result(await VerifyAsync(new { payload = text })));
    }

    [Fact]
    public async Task An_empty_body_or_very_long_text_is_Invalid()
    {
        Assert.Equal("Invalid", Result(await VerifyAsync(new { })));
        Assert.Equal("Invalid", Result(await VerifyAsync(new { payload = new string('A', 5000) })));
    }
}
