using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Api.IntegrationTests.Dashboard;

/// <summary>US-27: the state of the system at a glance.</summary>
public class DashboardTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/v1/dashboard/summary";

    [Fact]
    public async Task The_summary_counts_certificates_and_the_checks_of_the_last_seven_days()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        await issuer.CreateDraftAsync();
        await issuer.CreateDraftAsync();
        await issuer.CreatePendingAsync();
        var issued = await issuer.CreatePendingAsync();
        var number = await approver.ApproveAsync(issued);
        var revoked = await issuer.CreatePendingAsync();
        (await approver.RevokeAsync(revoked, await approver.ApproveAsync(revoked))).EnsureSuccessStatusCode();
        var now = DateTimeOffset.UtcNow;
        await api.QueryAsync(async db =>
        {
            db.VerificationLogs.AddRange(
                Check(VerificationResult.Authentic, now.AddMinutes(-3), issued),
                Check(VerificationResult.Authentic, now.AddDays(-6), issued),
                Check(VerificationResult.Tampered, now.AddMinutes(-2)),
                Check(VerificationResult.Invalid, now.AddMinutes(-1)),
                Check(VerificationResult.Invalid, now.AddDays(-8)));
            return await db.SaveChangesAsync();
        });
        var (auditor, _) = await api.SignedInAsync(StaffRoles.Auditor);

        var summary = await auditor.GetFromJsonAsync<JsonElement>(Url);

        var certificates = summary.GetProperty("certificates");
        Assert.Equal((2, 1, 1, 1), (Count(certificates, "draft"), Count(certificates, "pendingApproval"), Count(certificates, "issued"), Count(certificates, "revoked")));
        var checks = summary.GetProperty("verifications");
        Assert.Equal((2, 0, 1, 1), (Count(checks, "authentic"), Count(checks, "revoked"), Count(checks, "tampered"), Count(checks, "invalid")));
        var recent = summary.GetProperty("recentVerifications").EnumerateArray().ToList();
        Assert.Equal(["Invalid", "Tampered", "Authentic", "Authentic", "Invalid"], recent.Select(v => v.GetProperty("result").GetString()));
        Assert.Equal(number, recent[2].GetProperty("certificateNo").GetString());
        Assert.Equal(JsonValueKind.Null, recent[0].GetProperty("certificateNo").ValueKind);
        Assert.Equal("Qr", recent[0].GetProperty("method").GetString());
        Assert.DoesNotContain("ip", summary.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("NotChecked", summary.GetProperty("ledger").GetProperty("status").GetString());
    }

    [Fact]
    public async Task It_needs_a_login()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateHttpsClient().GetAsync(Url)).StatusCode);
    }

    private static VerificationLog Check(VerificationResult result, DateTimeOffset at, Guid? certificateId = null) =>
        new() { Result = result, VerifiedAt = at, CertificateId = certificateId, Method = VerificationMethod.Qr, Channel = VerificationChannel.QrLink, IpHash = new byte[32] };

    private static int Count(JsonElement counts, string name) => counts.GetProperty(name).GetInt32();
}
