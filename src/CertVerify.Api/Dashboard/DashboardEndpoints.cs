using AutoMapper;
using CertVerify.Application.Dashboard;
using CertVerify.Domain.VerificationLogs;
using static CertVerify.Api.Ledger.LedgerEndpoints;

namespace CertVerify.Api.Dashboard;

/// <summary>The first staff page (docs/05_API_Design.md section 2.6, US-27).</summary>
internal static class DashboardEndpoints
{
    public sealed record CertificateCounts(int Draft, int PendingApproval, int Issued, int Revoked);

    public sealed record VerificationCounts(int Authentic, int Revoked, int Tampered, int Invalid);

    public sealed record RecentVerificationResponse(DateTimeOffset VerifiedAt, VerificationResult Result, VerificationMethod Method, string? CertificateNo);

    public sealed record LedgerSummary(LedgerStatus Status, DateTimeOffset? CheckedAt);

    public sealed record DashboardResponse(
        CertificateCounts Certificates,
        VerificationCounts Verifications,
        IReadOnlyList<RecentVerificationResponse> RecentVerifications,
        LedgerSummary Ledger);

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/dashboard/summary", async (GetDashboardHandler handler, IMapper mapper, CancellationToken ct) =>
                TypedResults.Ok(mapper.Map<DashboardResponse>(await handler.HandleAsync(ct))))
            .WithTags("Dashboard").RequireAuthorization()
            .WithSummary("Certificates by status, the public checks of the last 7 days, and ledger health");
        return app;
    }
}
