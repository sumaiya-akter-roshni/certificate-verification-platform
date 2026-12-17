using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-07: reject a pending certificate with a reason.</summary>
public class RejectTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static Task<HttpResponseMessage> RejectAsync(HttpClient client, Guid id, string? reason) =>
        client.PostAsJsonAsync($"/api/v1/certificates/{id}/reject", new { reason });

    [Fact]
    public async Task Rejected_certificate_goes_back_to_Draft_with_the_reason()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();

        var response = await RejectAsync(approver, id, "  GPA does not match the tabulation sheet.  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var record = await issuer.GetFromJsonAsync<JsonElement>($"/api/v1/certificates/{id}");
        Assert.Equal("Draft", record.GetProperty("status").GetString());
        Assert.Equal("GPA does not match the tabulation sheet.", record.GetProperty("rejectionReason").GetString());
        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Reject));
        Assert.Equal(approverUser.Id, audit.UserId);
        Assert.Contains("tabulation sheet", audit.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_issuer_can_fix_and_resubmit_and_the_reason_is_cleared()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var roll = NextRoll();
        var id = await issuer.CreatePendingAsync(Draft(roll, gpa: 4.00m));
        await RejectAsync(approver, id, "GPA should be 4.50.");
        var etag = (await issuer.GetAsync($"/api/v1/certificates/{id}")).Headers.ETag!.Tag;

        var edit = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/certificates/{id}") { Content = JsonContent.Create(Draft(roll, gpa: 4.50m)) };
        edit.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.OK, (await issuer.SendAsync(edit)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await issuer.PostAsync($"/api/v1/certificates/{id}/submit", null)).StatusCode);

        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        Assert.Equal(CertificateStatus.PendingApproval, saved.Status);
        Assert.Null(saved.RejectionReason);
        Assert.Equal(4.50m, saved.Gpa);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  no ")]
    public async Task A_reason_is_required(string? reason)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();

        var response = await RejectAsync(approver, id, reason);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("reason", out _));
        Assert.Equal(CertificateStatus.PendingApproval, (await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id))).Status);
    }

    [Fact]
    public async Task The_creator_cannot_reject_their_own_certificate()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var id = await admin.CreatePendingAsync();

        var response = await RejectAsync(admin, id, "Rejecting my own work.");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Only_pending_certificates_can_be_rejected()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var (draft, _) = await issuer.CreateDraftAsync();
        var issued = await issuer.CreatePendingAsync();
        await approver.PostAsync($"/api/v1/certificates/{issued}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, (await RejectAsync(approver, draft, "Not ready yet.")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await RejectAsync(approver, issued, "Too late now.")).StatusCode);
    }
}
