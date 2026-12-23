using System.Buffers.Text;
using System.Text.Json.Serialization;
using AutoMapper;
using CertVerify.Api.Documentation;
using CertVerify.Api.Setup;
using CertVerify.Application.PublicVerify;
using CertVerify.Application.Signing;
using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Api.PublicVerify;

/// <summary>Public verification, no login (docs/05_API_Design.md section 3). 30 requests a minute per IP.</summary>
internal static class PublicVerifyEndpoints
{
    /// <summary>The result of a check. Fields that do not apply are left out.</summary>
    /// <param name="Result">Decide by this one, not by the HTTP status: the status is 200 for all four results.</param>
    /// <param name="CheckedAt">When it was checked.</param>
    /// <param name="Certificate">What the certificate says, to compare with the paper. Only with `Authentic` and `Revoked`.</param>
    /// <param name="RevokedAt">The day it was revoked. Only with `Revoked`. The reason is never shown to the public.</param>
    /// <param name="KeyId">The key that signed it, one of `GET /.well-known/certificate-keys`. Only with `Authentic` and `Revoked`.</param>
    public sealed record VerifyResponse(
        VerificationResult Result,
        DateTimeOffset CheckedAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PublicCertificate? Certificate,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? RevokedAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? KeyId);

    public static IEndpointRouteBuilder MapPublicVerifyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/public/verify").WithTags("Public verify").AllowAnonymous().RequireRateLimiting(RateLimits.PublicPolicy);

        // POST, so the registration number is never written into URLs or server logs.
        group.MapPost("/number", VerifyByNumberAsync).WithName("VerifyByNumber").Takes(Examples.ByNumber).AnswersOneOf(FourResults);
        group.MapPost("/search", VerifyBySearchAsync).WithName("VerifyBySearch").Takes(Examples.ByExam).AnswersOneOf(FourResults);
        group.MapPost("/qr", VerifyByQrAsync).WithName("VerifyByQr").Takes(Examples.ByQr).AnswersOneOf(FourResults);
        group.MapGet("/{token}", VerifyByTokenAsync).WithName("VerifyByToken").AnswersOneOf(FourResults);

        app.MapGroup("/.well-known").WithTags("Public verify").AllowAnonymous().RequireRateLimiting(RateLimits.PublicPolicy)
            .MapGet("/certificate-keys", PublishedKeysAsync).WithName("GetPublicKeys").Answers(Examples.PublicKeys);

        return app;
    }

    private static EndpointDescription.Named<VerifyResponse>[] FourResults => [Examples.Authentic, Examples.Revoked, Examples.Invalid, Examples.Tampered];

    /// <summary>A JWK Set (RFC 7517) with public ES256 keys only.</summary>
    /// <param name="Keys">Every key whose certificates are valid, also the retired ones.</param>
    public sealed record KeySet(IReadOnlyList<PublicKey> Keys);

    /// <summary>One public key, in the form of RFC 7517.</summary>
    /// <param name="Kid">The key ID. The signed part of a QR names the key it needs.</param>
    /// <param name="Kty">The kind of key: always `EC`.</param>
    /// <param name="Crv">The curve: always `P-256`.</param>
    /// <param name="Use">What it is for: always `sig`, to check signatures.</param>
    /// <param name="Alg">The algorithm: always `ES256`.</param>
    /// <param name="X">The x coordinate of the point, in base64url.</param>
    /// <param name="Y">The y coordinate of the point, in base64url.</param>
    public sealed record PublicKey(string Kid, string Kty, string Crv, string Use, string Alg, string X, string Y);

    /// <summary>The public keys of the Board</summary>
    /// <remarks>
    /// With these keys any program can check the signature inside a QR by itself, also without the internet. The scan page of the website does so when the phone is offline.
    ///
    /// It is a JWK Set (RFC 7517) at a fixed address. The answer may be kept for an hour.
    /// </remarks>
    /// <returns>The keys whose certificates are valid.</returns>
    internal static async Task<IResult> PublishedKeysAsync(IPublicKeys publicKeys, HttpContext http, CancellationToken ct)
    {
        var keys = await publicKeys.ListTrustedAsync(ct);
        http.Response.Headers.CacheControl = "public, max-age=3600";
        return TypedResults.Ok(new KeySet(
            [.. keys.Select(k => new PublicKey(k.Kid, "EC", "P-256", "sig", "ES256", Base64Url.EncodeToString(k.X), Base64Url.EncodeToString(k.Y)))]));
    }

    /// <summary>By the link in the QR</summary>
    /// <remarks>
    /// The camera of a phone opens the link in the QR, `/v/` and then the token. That page asks this endpoint.
    ///
    /// A token that does not exist, or has another form, gives `Invalid`.
    /// </remarks>
    /// <param name="token">The 12 characters after `/v/` in the link.</param>
    /// <returns>The result of the check.</returns>
    internal static async Task<IResult> VerifyByTokenAsync(string token, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.ByTokenAsync(token, ClientIp(http), ct));

    /// <summary>By certificate number and registration number</summary>
    /// <remarks>
    /// For someone who holds a printed certificate: both numbers are printed on it. Small and capital letters, and spaces around the numbers, make no difference.
    ///
    /// A wrong registration number gives the same `Invalid` as a number that does not exist. So nobody can read other people's certificates by counting up the numbers.
    /// </remarks>
    /// <param name="search">The two numbers from the certificate.</param>
    /// <returns>The result of the check.</returns>
    internal static async Task<IResult> VerifyByNumberAsync(NumberSearch? search, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.ByNumberAsync(search ?? new NumberSearch(null, null), ClientIp(http), ct));

    /// <summary>By exam, year, roll and registration number</summary>
    /// <remarks>
    /// For someone who does not have the certificate number. All four must be right. When one is wrong the answer is `Invalid`, and it does not say which one.
    /// </remarks>
    /// <param name="search">The exam and the two numbers of the student.</param>
    /// <returns>The result of the check.</returns>
    internal static async Task<IResult> VerifyBySearchAsync(ExamSearch? search, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct) =>
        Answer(http, mapper, await handler.BySearchAsync(search ?? new ExamSearch(null, null, null, null), ClientIp(http), ct));

    /// <summary>The text that was read from a QR.</summary>
    /// <param name="Payload">The text exactly as it is in the QR: the whole link, or only the signed part after the #. Up to 2048 characters.</param>
    /// <param name="Channel">Who asks: `Web`, or `Mobile` for a phone app. It is only noted in the log of checks. Without it, `Web`.</param>
    public sealed record QrRequest(string? Payload, string? Channel = null);

    /// <summary>By the text inside the QR</summary>
    /// <remarks>
    /// The strongest check, for a program that reads the QR itself. It looks at the signed part, which is the text after the #:
    ///
    /// - It was changed, or signed with another key: `Tampered`.
    /// - It cannot be read: `Invalid`.
    /// - The signature is right: the stored record must also be the same as the one that was signed. If not, `Tampered`.
    ///
    /// To try it, download the QR of an issued certificate, read it with a phone, and send the text.
    /// </remarks>
    /// <param name="request">The text from the QR.</param>
    /// <returns>The result of the check.</returns>
    internal static async Task<IResult> VerifyByQrAsync(QrRequest? request, VerifyCertificateHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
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
