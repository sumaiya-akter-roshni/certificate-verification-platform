using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Ledger;

/// <summary>Ledger health and "Check now" (docs/05_API_Design.md section 2.6, US-23), and its public end (ADR-0012).</summary>
internal static class LedgerEndpoints
{
    public enum LedgerStatus
    {
        NotChecked,
        Healthy,
        Broken,
    }

    public sealed record LedgerHealthResponse(
        LedgerStatus Status,
        DateTimeOffset? CheckedAt,
        long EntriesChecked,
        long? BrokenSequence,
        LedgerProblem? Problem);

    public static IEndpointRouteBuilder MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/ledger").WithTags("Ledger");

        group.MapGet("/health", async (ILedgerChecks checks, IMapper mapper, CancellationToken ct) => TypedResults.Ok(ToResponse(await checks.LatestAsync(ct), mapper)))
            .RequireAuthorization(StaffRoles.Auditor).WithSummary("Auditor: the last ledger check");

        group.MapPost("/check", async (CheckLedgerHandler handler, ICurrentUser user, IMapper mapper, CancellationToken ct) =>
                TypedResults.Ok(ToResponse(await handler.HandleAsync(user.UserId, ct), mapper)))
            .RequireAuthorization(StaffRoles.SuperAdmin).WithSummary("Super Admin: check the whole ledger now");

        var published = app.MapGroup("/api/v1/public/ledger").WithTags("Public ledger").AllowAnonymous().RequireRateLimiting(RateLimits.PublicPolicy);
        published.MapGet("/head", HeadAsync).WithSummary("The last entry of the last healthy check. Keep a copy: if it ever changes, the ledger was rewritten").Produces<LedgerHeadResponse>().MayAnswer(404);
        published.MapGet("/roots", RootsAsync).WithSummary("The Merkle root of each finished day, newest first. Days are in Bangladesh time").Produces<PagedResult<DailyRootResponse>>();
        published.MapGet("/entries/{sequence:long}", EntryAsync).WithSummary("The hash of one entry, to compare with a copy").Produces<LedgerEntryResponse>().MayAnswer(404);

        return app;
    }

    public sealed record LedgerHeadResponse(DateTimeOffset CheckedAt, long Sequence, string EntryHash);

    public sealed record LedgerEntryResponse(long Sequence, string EntryHash);

    /// <param name="RootHash">The Merkle root of the entry hashes FirstSequence to LastSequence, in hex (S14).</param>
    public sealed record DailyRootResponse(DateOnly Day, string RootHash, long FirstSequence, long LastSequence, int EntryCount);

    private static async Task<IResult> RootsAsync(int? page, int? pageSize, IMerkleRoots roots, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var (p, size) = PagedResult<DailyMerkleRoot>.Clamp(page, pageSize);
        var result = await roots.ListAsync(p, size, ct);
        return TypedResults.Ok(new PagedResult<DailyRootResponse>(mapper.Map<List<DailyRootResponse>>(result.Items), result.Page, result.PageSize, result.TotalCount));
    }

    private static async Task<IResult> HeadAsync(ILedgerChecks checks, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return await checks.LatestHealthyAsync(ct) is { } check
            ? TypedResults.Ok(mapper.Map<LedgerHeadResponse>(check))
            : ApiProblems.NotFound("The ledger was not checked yet.");
    }

    private static async Task<IResult> EntryAsync(long sequence, ILedgerChecks checks, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return await checks.FindEntryHashAsync(sequence, ct) is { } hash
            ? TypedResults.Ok(new LedgerEntryResponse(sequence, Convert.ToHexStringLower(hash)))
            : ApiProblems.NotFound("The ledger has no such entry.");
    }

    /// <param name="check">Null when the ledger was never checked.</param>
    public static LedgerStatus StatusOf(LedgerCheck? check) => check switch
    {
        null => LedgerStatus.NotChecked,
        { IsHealthy: true } => LedgerStatus.Healthy,
        _ => LedgerStatus.Broken,
    };

    private static LedgerHealthResponse ToResponse(LedgerCheck? check, IMapper mapper) => check is null
        ? new(LedgerStatus.NotChecked, null, 0, null, null)
        : mapper.Map<LedgerHealthResponse>(check);
}
