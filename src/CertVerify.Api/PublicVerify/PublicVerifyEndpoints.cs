using System.Text.Json.Serialization;
using CertVerify.Api.Setup;
using CertVerify.Application.PublicVerify;
using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Api.PublicVerify;

/// <summary>Public verification, no login (docs/05_API_Design.md section 3). 30 requests a minute per IP.</summary>
internal static class PublicVerifyEndpoints
{
    /// <summary>The same shape for every result. Fields that do not apply are left out.</summary>
    public sealed record VerifyResponse(
        VerificationResult Result,
        DateTimeOffset CheckedAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PublicCertificate? Certificate,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? RevokedAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? KeyId);

    public static IEndpointRouteBuilder MapPublicVerifyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/public").WithTags("Public verify").AllowAnonymous().RequireRateLimiting(RateLimits.PublicPolicy);

        group.MapGet("/verify/{token}", VerifyByTokenAsync);
        group.MapGet("/verify", VerifyByNumberAsync);
        // POST, so the registration number is never written into URLs or server logs.
        group.MapPost("/verify/search", VerifyBySearchAsync);

        return app;
    }

    private static async Task<IResult> VerifyByTokenAsync(string token, VerifyCertificateHandler handler, HttpContext http, CancellationToken ct) =>
        Answer(http, await handler.ByTokenAsync(token, ClientIp(http), ct));

    private static async Task<IResult> VerifyByNumberAsync(string? certificateNo, VerifyCertificateHandler handler, HttpContext http, CancellationToken ct) =>
        Answer(http, await handler.ByNumberAsync(certificateNo, ClientIp(http), ct));

    private static async Task<IResult> VerifyBySearchAsync(ExamSearch? search, VerifyCertificateHandler handler, HttpContext http, CancellationToken ct) =>
        Answer(http, await handler.BySearchAsync(search ?? new ExamSearch(null, null, null, null), ClientIp(http), ct));

    private static string? ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    private static IResult Answer(HttpContext http, VerificationAnswer answer)
    {
        // A revocation must show at once, so no cache may keep an old answer.
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new VerifyResponse(answer.Result, answer.CheckedAt, answer.Certificate, answer.RevokedAt, answer.KeyId));
    }
}
