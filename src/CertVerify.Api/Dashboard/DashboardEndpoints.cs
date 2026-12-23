using AutoMapper;
using CertVerify.Api.Documentation;
using CertVerify.Application.Dashboard;
using CertVerify.Domain.VerificationLogs;
using static CertVerify.Api.Ledger.LedgerEndpoints;

namespace CertVerify.Api.Dashboard;

/// <summary>The first staff page (docs/05_API_Design.md section 2.6, US-27).</summary>
internal static class DashboardEndpoints
{
    /// <summary>How many certificates there are now, by status.</summary>
    /// <param name="Draft">Being written.</param>
    /// <param name="PendingApproval">Waiting for an Approver.</param>
    /// <param name="Issued">Signed and valid.</param>
    /// <param name="Revoked">Cancelled for good.</param>
    public sealed record CertificateCounts(int Draft, int PendingApproval, int Issued, int Revoked);

    /// <summary>How many public checks there were in the last 7 days, by result.</summary>
    /// <param name="Authentic">Genuine and valid.</param>
    /// <param name="Revoked">Genuine, but cancelled.</param>
    /// <param name="Tampered">Changed after signing. Look into each one.</param>
    /// <param name="Invalid">No such certificate, or a number typed wrong.</param>
    public sealed record VerificationCounts(int Authentic, int Revoked, int Tampered, int Invalid);

    /// <summary>One public check.</summary>
    /// <param name="VerifiedAt">When it was.</param>
    /// <param name="Result">What the answer was.</param>
    /// <param name="Method">How the person checked.</param>
    /// <param name="CertificateNo">The certificate. Null when no certificate was found.</param>
    public sealed record RecentVerificationResponse(DateTimeOffset VerifiedAt, VerificationResult Result, VerificationMethod Method, string? CertificateNo);

    /// <summary>The last check of the ledger, in short.</summary>
    /// <param name="Status">Whether the ledger is unbroken.</param>
    /// <param name="CheckedAt">When it was checked. Null when it never was.</param>
    public sealed record LedgerSummary(LedgerStatus Status, DateTimeOffset? CheckedAt);

    /// <summary>The numbers on the first staff page.</summary>
    /// <param name="Certificates">All certificates, by status.</param>
    /// <param name="Verifications">The public checks of the last 7 days, by result.</param>
    /// <param name="RecentVerifications">The newest 5 public checks, newest first.</param>
    /// <param name="Ledger">The last check of the ledger.</param>
    public sealed record DashboardResponse(
        CertificateCounts Certificates,
        VerificationCounts Verifications,
        IReadOnlyList<RecentVerificationResponse> RecentVerifications,
        LedgerSummary Ledger);

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/v1/dashboard").WithTags("Dashboard").RequireAuthorization()
            .MapGet("/summary", SummaryAsync).WithName("GetDashboard").Answers(Examples.Dashboard);
        return app;
    }

    /// <summary>All the numbers of the first staff page</summary>
    /// <remarks>
    /// One request for the whole page: the certificates by status, the public checks of the last 7 days, the newest checks, and the state of the ledger.
    /// </remarks>
    /// <returns>The numbers of this moment.</returns>
    internal static async Task<IResult> SummaryAsync(GetDashboardHandler handler, IMapper mapper, CancellationToken ct) =>
        TypedResults.Ok(mapper.Map<DashboardResponse>(await handler.HandleAsync(ct)));
}
