using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Users;
using CertVerify.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-10: download the QR (PNG) and the digital certificate (PDF) of an issued certificate.</summary>
public class DownloadTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Issuer, HttpClient Approver, Guid Id, string Number)> IssuedAsync(object? draft = null)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(draft);
        var approved = await (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).Content.ReadFromJsonAsync<JsonElement>();
        return (issuer, approver, id, approved.GetProperty("certificateNo").GetString()!);
    }

    private static int PngWidth(byte[] png) => BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));

    [Fact]
    public async Task Issuer_downloads_a_QR_png_of_at_least_the_asked_size()
    {
        var (issuer, _, id, number) = await IssuedAsync();

        var response = await issuer.GetAsync($"/api/v1/certificates/{id}/qr.png?size=300");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"{number}-qr.png", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        var png = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        Assert.InRange(PngWidth(png), 300, 400);
        Assert.True(PngWidth((await issuer.GetByteArrayAsync($"/api/v1/certificates/{id}/qr.png"))) >= 600);
    }

    [Fact]
    public async Task Approver_downloads_the_PDF_and_it_is_not_cached()
    {
        var (_, approver, id, number) = await IssuedAsync();

        var response = await approver.GetAsync($"/api/v1/certificates/{id}/certificate.pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains(number, response.Content.Headers.ContentDisposition!.ToString(), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var pdf = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF"u8.ToArray(), pdf[..4]);
    }

    [Theory]
    [InlineData("মোছাঃ সুমাইয়া আক্তার")]
    [InlineData("মো. রফিকুল ইসলাম (Rafiqul Islam)")]
    [InlineData("শ্রীকৃষ্ণ চন্দ্র ক্ষত্রিয় ১২")]
    [InlineData("র\u200D্যাবেয়া খাতুন উদ্\u200Cদিন")] // invisible joiners, as Bangla keyboards type them
    public async Task A_name_in_Bangla_gives_a_PDF(string name)
    {
        var (issuer, _, id, _) = await IssuedAsync(Draft(studentName: name));

        var response = await issuer.GetAsync($"/api/v1/certificates/{id}/certificate.pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("%PDF"u8.ToArray(), (await response.Content.ReadAsByteArrayAsync())[..4]);
    }

    [Fact]
    public async Task The_QR_holds_the_verify_link_and_a_JWS_that_checks_with_the_Board_key()
    {
        var (_, _, id, number) = await IssuedAsync(Draft(studentName: "Student Qr"));
        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken).SingleAsync());

        await using var scope = api.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<GetCertificateDocumentHandler>().HandleAsync(id, DocumentFile.Qr);

        Assert.Equal(DocumentStatus.Done, result.Status);
        var parts = result.Document!.QrContent.Split('#');
        Assert.Equal($"https://verify.example/v/{token}", parts[0]);
        var check = CertificateJws.Verify(parts[1], kid => kid == ApiFactory.CertificateKid ? ApiFactory.CertificateKey : null);
        Assert.Equal(SignatureCheck.Valid, check.Result);
        Assert.Equal(number, check.Payload!.CertificateNo);
        Assert.Equal("Student Qr", check.Payload.StudentName);
        Assert.InRange(result.Document.QrContent.Length, 300, 600);
    }

    [Fact]
    public async Task A_record_changed_in_the_database_after_signing_gets_no_QR()
    {
        var (issuer, _, id, _) = await IssuedAsync();
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.FatherName, "Someone Else")));

        var png = await issuer.GetAsync($"/api/v1/certificates/{id}/qr.png");
        var pdf = await issuer.GetAsync($"/api/v1/certificates/{id}/certificate.pdf");

        Assert.Equal(HttpStatusCode.Conflict, png.StatusCode);
        Assert.Equal("https://verify.example/errors/record-mismatch", (await png.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString());
        Assert.Equal(HttpStatusCode.Conflict, pdf.StatusCode);
    }

    [Fact]
    public async Task Drafts_and_pending_certificates_have_no_downloads()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (draft, _) = await issuer.CreateDraftAsync();
        var pending = await issuer.CreatePendingAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await issuer.GetAsync($"/api/v1/certificates/{draft}/qr.png")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await issuer.GetAsync($"/api/v1/certificates/{pending}/certificate.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await issuer.GetAsync($"/api/v1/certificates/{Guid.NewGuid()}/qr.png")).StatusCode);
    }

    [Theory]
    [InlineData(299)]
    [InlineData(2001)]
    public async Task QR_size_out_of_range_is_refused(int size)
    {
        var (issuer, _, id, _) = await IssuedAsync();

        var response = await issuer.GetAsync($"/api/v1/certificates/{id}/qr.png?size={size}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task An_auditor_cannot_download()
    {
        var (_, _, id, _) = await IssuedAsync();
        var (auditor, _) = await api.SignedInAsync(StaffRoles.Auditor);

        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync($"/api/v1/certificates/{id}/certificate.pdf")).StatusCode);
    }
}
