using System.Text.Json.Serialization;
using AutoMapper;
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

        group.MapGet("/verify/{token}", VerifyByTokenAsync).WithSummary("By the token in the QR link").Produces<VerifyResponse>();
        group.MapGet("/verify", VerifyByNumberAsync).WithSummary("By certificate number").Produces<VerifyResponse>();
        // POST, so the registration number is never written into URLs or server logs.
        group.MapPost("/verify/search", VerifyBySearchAsync).WithSummary("By exam type, year, roll and registration number").Produces<VerifyResponse>();
        group.MapPost("/verify/qr", VerifyByQrAsync).WithSummary("By the text inside the QR").Produces<VerifyResponse>();

        return app;
    }

    private static async Task<IResult> VerifyByTokenAsync(string token, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.ByTokenAsync(token, ClientIp(http), ct));

    private static async Task<IResult> VerifyByNumberAsync(string? certificateNo, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.ByNumberAsync(certificateNo, ClientIp(http), ct));

    private static async Task<IResult> VerifyBySearchAsync(ExamSearch? search, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.BySearchAsync(search ?? new ExamSearch(null, null, null, null), ClientIp(http), ct));

    /// <summary><c>payload</c> is the QR text: the JWS, or the whole link with it after #. <c>channel</c>: Web (default) or Mobile.</summary>
    public sealed record QrRequest(string? Payload, string? Channel);

    private static async Task<IResult> VerifyByQrAsync(QrRequest? request, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        var channel = string.Equals(request?.Channel, "mobile", StringComparison.OrdinalIgnoreCase) ? VerificationChannel.Mobile : VerificationChannel.Web;
        return Answer(http, mapper, await handler.ByQrAsync(request?.Payload, channel, ClientIp(http), ct));
    }

    private static string? ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    private static IResult Answer(HttpContext http, IMapper mapper, VerificationAnswer answer)
    {
        // A revocation must show at once, so no cache may keep an old answer.
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(mapper.Map<VerifyResponse>(answer));
    }
}
