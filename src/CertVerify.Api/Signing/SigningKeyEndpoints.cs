using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Signing;

/// <summary>US-25: the Board's signing keys and their rotation (docs/05_API_Design.md section 2.9).</summary>
internal static class SigningKeyEndpoints
{
    /// <param name="IsTrusted">False when its certificates would show Tampered: Compromised, or not named in the settings.</param>
    public sealed record SigningKeyResponse(
        string Kid, string Algorithm, SigningKeyStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? RetiredAt, int CertificatesSigned, bool IsTrusted);

    /// <param name="Status">Its status in the list; null while this server's key is not in it yet.</param>
    public sealed record ServerKeyResponse(string Kid, string Fingerprint, SigningKeyStatus? Status);

    public sealed record SigningKeysResponse(IReadOnlyList<SigningKeyResponse> Keys, ServerKeyResponse ServerKey);

    /// <param name="Kid">The key ID of this server's key, typed again.</param>
    public sealed record RotateRequest(string? Kid);

    public static IEndpointRouteBuilder MapSigningKeyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/signing-keys").WithTags("Signing keys").RequireAuthorization(StaffRoles.SuperAdmin);

        group.MapGet("", ListAsync).WithSummary("Super Admin: every signing key, and the key this server holds").Produces<SigningKeysResponse>();
        group.MapPost("/rotate", RotateAsync)
            .WithSummary("Super Admin: make the key this server holds the active key. The old key is retired; its certificates stay valid")
            .Produces<SigningKeysResponse>().MayAnswer(409, 422);

        return app;
    }

    private static async Task<IResult> ListAsync(ISigningKeys keys, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(mapper.Map<SigningKeysResponse>(await keys.ListAsync(ct)));
    }

    private static async Task<IResult> RotateAsync(RotateRequest request, RotateSigningKeyHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request.Kid, ct);
        return result.Status switch
        {
            RotationStatus.Done => TypedResults.Ok(mapper.Map<SigningKeysResponse>(result.Keys)),
            RotationStatus.Invalid => ApiProblems.Validation(new Dictionary<string, string[]> { ["kid"] = [result.Message!] }),
            RotationStatus.KidMismatch => ApiProblems.Problem("kid-mismatch", result.Message!, StatusCodes.Status409Conflict),
            RotationStatus.AlreadyActive => ApiProblems.Problem("already-active", result.Message!, StatusCodes.Status409Conflict),
            RotationStatus.UsedBefore => ApiProblems.Problem("key-used-before", result.Message!, StatusCodes.Status409Conflict),
            RotationStatus.OldKeyNotTrusted => ApiProblems.Problem("old-key-not-trusted", result.Message!, StatusCodes.Status409Conflict),
            _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
        };
    }
}
