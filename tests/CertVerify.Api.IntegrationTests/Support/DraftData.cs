using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Exams;
using CertVerify.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>Valid draft bodies with a fresh roll each time, and a helper to save one.</summary>
public static class DraftData
{
    private static int _roll = 200000;

    public static Guid Ssc2025 { get; } = SeedData.Exams.Single(e => e.Type == ExamType.Ssc && e.Year == 2025).Id;
    public static Guid Institution { get; } = SeedData.Institutions[0].Id;

    public static string NextRoll() => Interlocked.Increment(ref _roll).ToString(CultureInfo.InvariantCulture);

    public static object Draft(string? rollNo = null, decimal gpa = 4.75m, Guid? examId = null, string studentName = "Student A") => new
    {
        examId = examId ?? Ssc2025,
        institutionId = Institution,
        rollNo = rollNo ?? NextRoll(),
        registrationNo = "2122334455",
        studentGroup = "Science",
        gpa,
        studentName,
        fatherName = "Father A",
        motherName = "Mother A",
        dateOfBirth = "2009-01-01",
    };

    /// <summary>Saves a draft and sends it for approval; returns its id.</summary>
    public static async Task<Guid> CreatePendingAsync(this HttpClient issuer, object? draft = null)
    {
        var (id, _) = await issuer.CreateDraftAsync(draft);
        var submit = await issuer.PostAsync($"/api/v1/certificates/{id}/submit", null);
        if (!submit.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Draft not submitted: {(int)submit.StatusCode}");
        }
        return id;
    }

    /// <summary>Saves a draft and returns its id and ETag.</summary>
    public static async Task<(Guid Id, string ETag)> CreateDraftAsync(this HttpClient client, object? draft = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/certificates", draft ?? Draft());
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Draft not saved: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("id").GetGuid(), response.Headers.ETag!.Tag);
    }

    /// <summary>Approves a pending certificate; returns its number.</summary>
    public static async Task<string> ApproveAsync(this HttpClient approver, Guid id)
    {
        var response = await approver.PostAsync($"/api/v1/certificates/{id}/approve", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("certificateNo").GetString()!;
    }

    public static Task<HttpResponseMessage> RevokeAsync(this HttpClient client, Guid id, string? confirmCertificateNo, string? reason = "Issued by mistake") =>
        client.PostAsJsonAsync($"/api/v1/certificates/{id}/revoke", new { reason, confirmCertificateNo });

    /// <summary>What the QR of an issued certificate holds: the whole link with the signed data.</summary>
    public static async Task<string> QrTextAsync(this ApiFactory api, Guid id)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<GetCertificateDocumentHandler>().HandleAsync(id, DocumentFile.Qr)).Document!.QrContent;
    }
}
