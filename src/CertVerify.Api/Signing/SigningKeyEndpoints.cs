using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Application.Signing;
using CertVerify.Domain.Signing;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Signing;

/// <summary>US-25: the Board's signing keys and their rotation (docs/05_API_Design.md section 2.9).</summary>
internal static class SigningKeyEndpoints
{
    /// <summary>A key of the Board. The private part is never shown.</summary>
    /// <param name="Kid">The key ID.</param>
    /// <param name="Algorithm">How it signs: always `ES256`.</param>
    /// <param name="Status">What it is used for now.</param>
    /// <param name="CreatedAt">When it became the active key.</param>
    /// <param name="RetiredAt">When another key took its place. Null while it is active.</param>
    /// <param name="CertificatesSigned">How many certificates it signed.</param>
    /// <param name="IsTrusted">False when this server does not accept its certificates, so they show `Tampered`: the key is compromised, or its fingerprint is not in the settings of the server.</param>
    public sealed record SigningKeyResponse(
        string Kid, string Algorithm, SigningKeyStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? RetiredAt, int CertificatesSigned, bool IsTrusted);

    /// <summary>The key that this server holds and signs with.</summary>
    /// <param name="Kid">The key ID.</param>
    /// <param name="Fingerprint">The hash of the public key (SHA-256, in hex), to compare it with the key you made.</param>
    /// <param name="Status">Its status in the list. Null while it is not in the list, which is before the change to this key.</param>
    public sealed record ServerKeyResponse(string Kid, string Fingerprint, SigningKeyStatus? Status);

    /// <summary>All keys, and the one this server holds.</summary>
    /// <param name="Keys">Every key that was ever active, newest first.</param>
    /// <param name="ServerKey">The key that this server holds.</param>
    public sealed record SigningKeysResponse(IReadOnlyList<SigningKeyResponse> Keys, ServerKeyResponse ServerKey);

    /// <summary>The confirmation of a key change.</summary>
    /// <param name="Kid">The key ID of the key this server holds, typed again, so that nobody changes the key by mistake.</param>
    public sealed record RotateRequest(string? Kid);

    public static IEndpointRouteBuilder MapSigningKeyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/signing-keys").WithTags("Signing keys").RequireAuthorization(StaffRoles.SuperAdmin);

        group.MapGet("", ListAsync).WithName("ListSigningKeys").Answers(Examples.SigningKeys);
        group.MapPost("/rotate", RotateAsync).WithName("RotateSigningKey").Takes(Examples.NewKey).Answers(Examples.SigningKeys)
            .MayAnswer(
                ProblemType.KidMismatch, ProblemType.AlreadyActive, ProblemType.KeyUsedBefore, ProblemType.OldKeyNotTrusted,
                ProblemType.InvalidField("kid", "Type the key ID of the new key.", "The key ID is missing."));

        return app;
    }

    /// <summary>Super Admin: every signing key, and the key this server holds</summary>
    /// <remarks>
    /// When `serverKey` is not the active key, nothing can be approved: an approval answers `signing-unavailable`, and the approval of a whole file stops with the status `Failed`. Change the key with `POST /api/v1/signing-keys/rotate`.
    /// </remarks>
    /// <returns>The keys. No private key is shown.</returns>
    internal static async Task<IResult> ListAsync(ISigningKeys keys, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(mapper.Map<SigningKeysResponse>(await keys.ListAsync(ct)));
    }

    /// <summary>Super Admin: change to the key this server holds</summary>
    /// <remarks>
    /// First the new private key is put into the settings of the server, and the API is started again. Then this call makes it the active key. The old key is retired: it signs nothing new, and its certificates stay valid.
    ///
    /// A private key is never sent to this API.
    /// </remarks>
    /// <param name="request">The key ID, to confirm.</param>
    /// <returns>The change is done. New certificates are signed with this key.</returns>
    internal static async Task<IResult> RotateAsync(RotateRequest request, RotateSigningKeyHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request.Kid, ct);
        return result.Status switch
        {
            RotationStatus.Done => TypedResults.Ok(mapper.Map<SigningKeysResponse>(result.Keys)),
            RotationStatus.Invalid => ApiProblems.Validation(new Dictionary<string, string[]> { ["kid"] = [result.Message!] }),
            RotationStatus.KidMismatch => ApiProblems.Problem(ProblemType.KidMismatch, result.Message),
            RotationStatus.AlreadyActive => ApiProblems.Problem(ProblemType.AlreadyActive, result.Message),
            RotationStatus.UsedBefore => ApiProblems.Problem(ProblemType.KeyUsedBefore, result.Message),
            RotationStatus.OldKeyNotTrusted => ApiProblems.Problem(ProblemType.OldKeyNotTrusted, result.Message),
            _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
        };
    }
}
