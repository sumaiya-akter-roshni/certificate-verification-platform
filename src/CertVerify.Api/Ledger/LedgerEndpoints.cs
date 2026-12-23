using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Api.Setup;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Ledger;

/// <summary>Ledger health and "Check now" (docs/05_API_Design.md section 2.6, US-23), and its public end (ADR-0012).</summary>
internal static class LedgerEndpoints
{
    /// <summary>`Healthy`: the last check found nothing wrong. `Broken`: it found a problem. `NotChecked`: there was no check yet.</summary>
    public enum LedgerStatus
    {
        NotChecked,
        Healthy,
        Broken,
    }

    /// <summary>What the last check of the ledger found.</summary>
    /// <param name="Status">Whether the ledger is unbroken.</param>
    /// <param name="CheckedAt">When it was checked. Null when it never was.</param>
    /// <param name="EntriesChecked">How many entries are right, counted from the first.</param>
    /// <param name="BrokenSequence">The number of the first entry that is wrong or missing. Null when nothing is wrong.</param>
    /// <param name="Problem">What is wrong. Null when nothing is.</param>
    public sealed record LedgerHealthResponse(
        LedgerStatus Status,
        DateTimeOffset? CheckedAt,
        long EntriesChecked,
        long? BrokenSequence,
        LedgerProblem? Problem);

    public static IEndpointRouteBuilder MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/ledger").WithTags("Ledger");

        group.MapGet("/health", HealthAsync).WithName("GetLedgerHealth").RequireAuthorization(StaffRoles.Auditor).Answers(Examples.HealthyLedger);
        group.MapPost("/check", CheckAsync).WithName("CheckLedger").RequireAuthorization(StaffRoles.SuperAdmin).Answers(Examples.HealthyLedger);

        var published = app.MapGroup("/api/v1/public/ledger").WithTags("Public ledger").AllowAnonymous().RequireRateLimiting(RateLimits.PublicPolicy);

        published.MapGet("/head", HeadAsync).WithName("GetLedgerHead").Answers(Examples.LedgerHead)
            .MayAnswer(ProblemType.NotFound.When("The ledger was never checked, or no check was healthy.", NotChecked));
        published.MapGet("/roots", RootsAsync).WithName("ListLedgerRoots").Answers(Examples.DailyRoots);
        published.MapGet("/entries/{sequence:long}", EntryAsync).WithName("GetLedgerEntry").Answers(Examples.LedgerEntry)
            .MayAnswer(ProblemType.NotFound.When("The ledger has no entry with this number.", NoEntry));

        return app;
    }

    private const string NotChecked = "The ledger was not checked yet.";
    private const string NoEntry = "The ledger has no such entry.";

    /// <summary>The end of the ledger, as the last healthy check saw it.</summary>
    /// <param name="CheckedAt">When that check ran.</param>
    /// <param name="Sequence">The number of the last entry.</param>
    /// <param name="EntryHash">The hash of that entry (SHA-256, in hex).</param>
    public sealed record LedgerHeadResponse(DateTimeOffset CheckedAt, long Sequence, string EntryHash);

    /// <summary>One entry of the ledger. What it is about is not public, only its hash.</summary>
    /// <param name="Sequence">The number of the entry.</param>
    /// <param name="EntryHash">The hash of the entry (SHA-256, in hex).</param>
    public sealed record LedgerEntryResponse(long Sequence, string EntryHash);

    /// <summary>One hash that stands for all ledger entries of a day.</summary>
    /// <param name="Day">The day, in Bangladesh time.</param>
    /// <param name="RootHash">The Merkle root of the hashes of all entries of that day (SHA-256, in hex).</param>
    /// <param name="FirstSequence">The number of the first entry of the day.</param>
    /// <param name="LastSequence">The number of the last entry of the day.</param>
    /// <param name="EntryCount">How many entries the day has.</param>
    public sealed record DailyRootResponse(DateOnly Day, string RootHash, long FirstSequence, long LastSequence, int EntryCount);

    /// <summary>Auditor: the last check of the ledger</summary>
    /// <remarks>
    /// Every issued and every revoked certificate adds one entry to the ledger. Each entry holds the hash of the entry before it, so a change in the middle breaks the chain. The whole ledger is checked every night at 02:00 in Bangladesh time.
    /// </remarks>
    /// <returns>What the last check found.</returns>
    internal static async Task<IResult> HealthAsync(ILedgerChecks checks, IMapper mapper, CancellationToken ct) =>
        TypedResults.Ok(ToResponse(await checks.LatestAsync(ct), mapper));

    /// <summary>Super Admin: check the whole ledger now</summary>
    /// <remarks>
    /// Reads every entry and compares it with its certificate. The result is saved, and the check is written to the audit log. When something is wrong, every active Super Admin gets an email, if the server has a mail account.
    /// </remarks>
    /// <returns>What this check found. A broken ledger is also a 200: look at `status`.</returns>
    internal static async Task<IResult> CheckAsync(CheckLedgerHandler handler, ICurrentUser user, IMapper mapper, CancellationToken ct) =>
        TypedResults.Ok(ToResponse(await handler.HandleAsync(user.UserId, ct), mapper));

    /// <summary>One hash for each finished day, newest first</summary>
    /// <remarks>
    /// The root is one hash made from all ledger entries of a day (a Merkle root). Keep a copy: if a root of a past day ever changes, the ledger was rewritten. A day without entries has no root, and a new root appears after the next healthy check.
    /// </remarks>
    /// <param name="page">The page, from 1.</param>
    /// <param name="pageSize">How many days on a page: 20 when left out, 100 at most.</param>
    /// <returns>One page of days.</returns>
    internal static async Task<IResult> RootsAsync(int? page, int? pageSize, IMerkleRoots roots, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var (p, size) = PagedResult<DailyMerkleRoot>.Clamp(page, pageSize);
        var result = await roots.ListAsync(p, size, ct);
        return TypedResults.Ok(new PagedResult<DailyRootResponse>(mapper.Map<List<DailyRootResponse>>(result.Items), result.Page, result.PageSize, result.TotalCount));
    }

    /// <summary>The last entry of the ledger</summary>
    /// <remarks>
    /// The entry that the last healthy check ended with. Keep a copy, and ask for the same entry later with `GET /api/v1/public/ledger/entries/{sequence}`. If its hash ever changes, the ledger was rewritten.
    /// </remarks>
    /// <returns>The number and the hash of the entry.</returns>
    internal static async Task<IResult> HeadAsync(ILedgerChecks checks, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return await checks.LatestHealthyAsync(ct) is { } check
            ? TypedResults.Ok(mapper.Map<LedgerHeadResponse>(check))
            : ApiProblems.NotFound(NotChecked);
    }

    /// <summary>The hash of one entry, to compare with a copy</summary>
    /// <remarks>
    /// Entries are numbered from 1 without a gap.
    /// </remarks>
    /// <param name="sequence" example="1">The number of the entry.</param>
    /// <returns>The hash of the entry.</returns>
    internal static async Task<IResult> EntryAsync(long sequence, ILedgerChecks checks, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        return await checks.FindEntryHashAsync(sequence, ct) is { } hash
            ? TypedResults.Ok(new LedgerEntryResponse(sequence, Convert.ToHexStringLower(hash)))
            : ApiProblems.NotFound(NoEntry);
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
