using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CertVerify.AdminPortal.Api;

/// <summary>Calls the API as the signed-in staff member.</summary>
public sealed class StaffApi(HttpClient http)
{
    private const string GenericError = "Something went wrong. Please try again.";

    public async Task<IReadOnlyList<ExamOption>> GetExamsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ExamOption>>("api/v1/exams", ct) ?? [];

    /// <summary>The first 100 active institutes by name. Search as you type comes with the interactive form later.</summary>
    public async Task<IReadOnlyList<InstitutionOption>> GetInstitutionsAsync(CancellationToken ct = default) =>
        (await http.GetFromJsonAsync<PagedList<InstitutionOption>>("api/v1/institutions?pageSize=100", ct))?.Items ?? [];

    public async Task<PagedList<CertificateRow>> ListCertificatesAsync(string? status, int page, CancellationToken ct = default)
    {
        var query = $"api/v1/certificates?page={page}&pageSize={PageSize}";
        if (!string.IsNullOrEmpty(status))
        {
            query += "&status=" + Uri.EscapeDataString(status);
        }
        return await http.GetFromJsonAsync<PagedList<CertificateRow>>(query, ct) ?? new PagedList<CertificateRow>([], page, PageSize, 0);
    }

    /// <summary>Null when the certificate does not exist.</summary>
    public async Task<CertificateView?> GetCertificateAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/v1/certificates/{id}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        response.EnsureSuccessStatusCode();
        var certificate = await response.Content.ReadFromJsonAsync<CertificateView>(ct);
        return certificate! with { ETag = response.Headers.ETag?.Tag };
    }

    public async Task<SaveResult> CreateDraftAsync(DraftRequest draft, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/v1/certificates", draft, ct);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            return SaveResult.Saved(created.GetProperty("id").GetGuid(), response.Headers.ETag?.Tag);
        }
        return await FailureAsync(response, ct);
    }

    public async Task<SaveResult> UpdateDraftAsync(Guid id, string etag, DraftRequest draft, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"api/v1/certificates/{id}") { Content = JsonContent.Create(draft) };
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
        using var response = await http.SendAsync(request, ct);
        return response.IsSuccessStatusCode
            ? SaveResult.Saved(id, response.Headers.ETag?.Tag)
            : await FailureAsync(response, ct);
    }

    public async Task<SaveResult> DeleteDraftAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.DeleteAsync($"api/v1/certificates/{id}", ct);
        return response.IsSuccessStatusCode ? SaveResult.Saved(id, null) : await FailureAsync(response, ct);
    }

    public async Task<SaveResult> SubmitAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.PostAsync($"api/v1/certificates/{id}/submit", null, ct);
        return response.IsSuccessStatusCode ? SaveResult.Saved(id, null) : await FailureAsync(response, ct);
    }

    public async Task<SaveResult> ApproveAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.PostAsync($"api/v1/certificates/{id}/approve", null, ct);
        return response.IsSuccessStatusCode ? SaveResult.Saved(id, null) : await FailureAsync(response, ct);
    }

    public async Task<SaveResult> RejectAsync(Guid id, string? reason, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync($"api/v1/certificates/{id}/reject", new { reason }, ct);
        return response.IsSuccessStatusCode ? SaveResult.Saved(id, null) : await FailureAsync(response, ct);
    }

    /// <summary>A QR PNG or certificate PDF from the API, or the API's message when it refuses.</summary>
    public async Task<FileDownload> DownloadAsync(string path, CancellationToken ct = default)
    {
        using var response = await http.GetAsync(path, ct);
        if (response.IsSuccessStatusCode)
        {
            return new FileDownload(
                (int)response.StatusCode,
                await response.Content.ReadAsByteArrayAsync(ct),
                response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream",
                response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'),
                null);
        }

        var failure = await FailureAsync(response, ct);
        return new FileDownload((int)response.StatusCode, [], "", null, failure.Message);
    }

    /// <summary>The newest ledger check (Auditor and Super Admin).</summary>
    public async Task<LedgerHealth> GetLedgerHealthAsync(CancellationToken ct = default) =>
        (await http.GetFromJsonAsync<LedgerHealth>("api/v1/ledger/health", ct))!;

    /// <summary>Checks the whole ledger now (Super Admin).</summary>
    public async Task CheckLedgerAsync(CancellationToken ct = default)
    {
        using var response = await http.PostAsync("api/v1/ledger/check", null, ct);
        response.EnsureSuccessStatusCode();
    }

    public const int PageSize = 20;

    private static async Task<SaveResult> FailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var title = problem.TryGetProperty("title", out var t) ? t.GetString() ?? GenericError : GenericError;
            var type = problem.TryGetProperty("type", out var ty) ? ty.GetString() : null;
            var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (problem.TryGetProperty("errors", out var fields) && fields.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in fields.EnumerateObject())
                {
                    errors[field.Name] = field.Value.EnumerateArray().Select(m => m.GetString() ?? "").ToArray();
                }
            }

            return new SaveResult(null, response.StatusCode, title, errors, ProblemType: type);
        }
        catch (JsonException)
        {
            return new SaveResult(null, response.StatusCode, GenericError, new Dictionary<string, string[]>());
        }
    }
}

public sealed record ExamOption(Guid Id, string Type, short Year, string DisplayName);

public sealed record InstitutionOption(Guid Id, string Eiin, string Name, string District);

public sealed record PagedList<T>(List<T> Items, int Page, int PageSize, int TotalCount)
{
    public int PageCount => Math.Max(1, (TotalCount + PageSize - 1) / PageSize);
}

public sealed record CertificateRow(
    Guid Id,
    string? CertificateNo,
    string Status,
    string ExamName,
    string RollNo,
    string StudentName,
    string InstitutionName,
    decimal Gpa,
    Guid CreatedById,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public sealed record CertificateView(
    Guid Id,
    string? CertificateNo,
    string Status,
    Guid ExamId,
    string ExamName,
    Guid InstitutionId,
    string InstitutionName,
    string Eiin,
    string RollNo,
    string RegistrationNo,
    string StudentGroup,
    decimal Gpa,
    string StudentName,
    string FatherName,
    string MotherName,
    DateOnly DateOfBirth,
    string? RejectionReason,
    Guid CreatedById,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? IssuedAt,
    string? ApprovedByName,
    string? KeyId)
{
    /// <summary>Sent back in If-Match when saving an edit.</summary>
    public string? ETag { get; init; }

    public bool IsDraft => Status == "Draft";

    public bool IsPending => Status == "PendingApproval";
}

public sealed record DraftRequest(
    Guid? ExamId,
    Guid? InstitutionId,
    string? RollNo,
    string? RegistrationNo,
    string? StudentGroup,
    decimal? Gpa,
    string? StudentName,
    string? FatherName,
    string? MotherName,
    DateOnly? DateOfBirth);

/// <summary><see cref="FieldErrors"/> is keyed by the API's camelCase field name.</summary>
public sealed record SaveResult(
    Guid? Id,
    HttpStatusCode Status,
    string? Message,
    IReadOnlyDictionary<string, string[]> FieldErrors,
    string? ETag = null,
    string? ProblemType = null)
{
    public static SaveResult Saved(Guid id, string? etag) => new(id, HttpStatusCode.OK, null, new Dictionary<string, string[]>(), etag);

    public bool Succeeded => Id is not null;

    public bool IsDuplicateRoll => ProblemType?.EndsWith("/duplicate-roll", StringComparison.Ordinal) == true;
}

/// <summary><see cref="Status"/> is NotChecked, Healthy or Broken.</summary>
public sealed record LedgerHealth(string Status, DateTimeOffset? CheckedAt, long EntriesChecked, long? BrokenSequence, string? Problem);

public sealed record FileDownload(int StatusCode, byte[] Content, string ContentType, string? FileName, string? Message)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}
