using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CertVerify.PublicPortal.Api;

/// <summary>Calls the API's public verify endpoints for the visitor.</summary>
public sealed class VerifyApi(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>The answer, or null when the visitor has made too many checks this minute.</summary>
    public async Task<VerifyView?> ByTokenAsync(string token, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/v1/public/verify/{Uri.EscapeDataString(token)}", ct);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return null;
        }
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<VerifyView>(Json, ct)
            ?? throw new InvalidOperationException("The verify answer was empty.");
    }
}

public enum VerifyResult
{
    Authentic,
    Revoked,
    Invalid,
    Tampered,
}

public sealed record VerifyView(VerifyResult Result, DateTimeOffset CheckedAt, PublicCertificateView? Certificate, DateOnly? RevokedAt, string? KeyId);

public sealed record PublicCertificateView(
    string CertificateNo,
    string StudentName,
    string Exam,
    int Year,
    string Group,
    string Institute,
    string Eiin,
    decimal Gpa,
    DateOnly IssuedAt);
