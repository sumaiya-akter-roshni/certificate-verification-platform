using System.Net;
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
        (await http.GetFromJsonAsync<InstitutionPage>("api/v1/institutions?pageSize=100", ct))?.Items ?? [];

    public async Task<SaveResult> CreateDraftAsync(DraftRequest draft, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/v1/certificates", draft, ct);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            return SaveResult.Saved(created.GetProperty("id").GetGuid());
        }

        return await FailureAsync(response, ct);
    }

    private static async Task<SaveResult> FailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var title = problem.TryGetProperty("title", out var t) ? t.GetString() ?? GenericError : GenericError;
            var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (problem.TryGetProperty("errors", out var fields) && fields.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in fields.EnumerateObject())
                {
                    errors[field.Name] = field.Value.EnumerateArray().Select(m => m.GetString() ?? "").ToArray();
                }
            }

            return new SaveResult(null, response.StatusCode, title, errors);
        }
        catch (JsonException)
        {
            return new SaveResult(null, response.StatusCode, GenericError, new Dictionary<string, string[]>());
        }
    }
}

public sealed record ExamOption(Guid Id, string Type, short Year, string DisplayName);

public sealed record InstitutionOption(Guid Id, string Eiin, string Name, string District);

public sealed record InstitutionPage(List<InstitutionOption> Items, int Page, int PageSize, int TotalCount);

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
public sealed record SaveResult(Guid? Id, HttpStatusCode Status, string? Message, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public static SaveResult Saved(Guid id) => new(id, HttpStatusCode.Created, null, new Dictionary<string, string[]>());

    public bool IsDuplicateRoll => Status == HttpStatusCode.Conflict;
}
