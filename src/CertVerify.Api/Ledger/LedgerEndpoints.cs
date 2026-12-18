using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Ledger;

/// <summary>Ledger health and "Check now" (docs/05_API_Design.md section 2.6, US-23).</summary>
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

        group.MapGet("/health", async (ILedgerChecks checks, CancellationToken ct) => TypedResults.Ok(ToResponse(await checks.LatestAsync(ct))))
            .RequireAuthorization(StaffRoles.Auditor);

        group.MapPost("/check", async (CheckLedgerHandler handler, ICurrentUser user, CancellationToken ct) =>
                TypedResults.Ok(ToResponse(await handler.HandleAsync(user.UserId, ct))))
            .RequireAuthorization(StaffRoles.SuperAdmin);

        return app;
    }

    private static LedgerHealthResponse ToResponse(LedgerCheck? check) => check is null
        ? new(LedgerStatus.NotChecked, null, 0, null, null)
        : new(check.IsHealthy ? LedgerStatus.Healthy : LedgerStatus.Broken, check.CheckedAt, check.EntriesChecked, check.BrokenSequence, check.Problem);
}
