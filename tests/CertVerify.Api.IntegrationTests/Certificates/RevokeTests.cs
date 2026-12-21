using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-22: an Approver revokes an issued certificate, for good. US-18: everyone sees Revoked with its date.</summary>
public class RevokeTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Reason = "Issued to the wrong student";

    private async Task<(HttpClient Approver, TestUser User, Guid Id, string Number)> IssuedAsync(object? draft = null)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, user) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(draft);
        return (approver, user, id, await approver.ApproveAsync(id));
    }

    private Task<CertificateStatus> StatusAsync(Guid id) => api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.Status).SingleAsync());

    [Fact]
    public async Task Revoking_saves_who_when_and_why_with_a_ledger_and_an_audit_entry()
    {
        var (approver, user, id, number) = await IssuedAsync();

        var response = await approver.RevokeAsync(id, $" {number.ToLowerInvariant()} ", $"  {Reason} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Revoked", body.GetProperty("status").GetString());
        Assert.Equal(number, body.GetProperty("certificateNo").GetString());

        Assert.Equal(CertificateStatus.Revoked, await StatusAsync(id));
        var revocation = await api.QueryAsync(db => db.Revocations.SingleAsync(r => r.CertificateId == id));
        Assert.Equal((Reason, user.Id), (revocation.Reason, revocation.RevokedById));
        Assert.Equal(revocation.RevokedAt, body.GetProperty("revokedAt").GetDateTimeOffset());

        var entry = await api.QueryAsync(db => db.LedgerEntries.SingleAsync(e => e.CertificateId == id && e.EventType == LedgerEventType.Revoked));
        Assert.Equal(body.GetProperty("ledgerSequence").GetInt64(), entry.Sequence);
        Assert.Equal(LedgerChain.RevocationHash(revocation), entry.PayloadHash);
        Assert.Equal(LedgerChain.EntryHash(entry), entry.EntryHash);

        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Revoke));
        Assert.Equal(user.Id, audit.UserId);
        Assert.Contains(Reason, audit.Details!);

        var (superAdmin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var check = await (await superAdmin.PostAsync("/api/v1/ledger/check", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", check.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Token_number_roll_and_QR_all_say_Revoked_with_the_date_and_never_the_reason()
    {
        var roll = NextRoll();
        var (approver, _, id, number) = await IssuedAsync(Draft(roll));
        var qrText = await api.QrTextAsync(id);
        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
        (await approver.RevokeAsync(id, number, Reason)).EnsureSuccessStatusCode();
        using var anyone = api.CreateHttpsClient();

        HttpResponseMessage[] answers =
        [
            await anyone.GetAsync($"/api/v1/public/verify/{token}"),
            await anyone.PostAsJsonAsync("/api/v1/public/verify/number", new { certificateNo = number, registrationNo = "2122334455" }),
            await anyone.PostAsJsonAsync("/api/v1/public/verify/search", new { examType = "SSC", year = 2025, rollNo = roll, registrationNo = "2122334455" }),
            await anyone.PostAsJsonAsync("/api/v1/public/verify/qr", new { payload = qrText, channel = "Web" }),
        ];

        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(6)).DateTime).ToString("yyyy-MM-dd");
        foreach (var answer in answers)
        {
            var raw = await answer.Content.ReadAsStringAsync();
            var body = JsonDocument.Parse(raw).RootElement;
            Assert.Equal("Revoked", body.GetProperty("result").GetString());
            Assert.Equal(today, body.GetProperty("revokedAt").GetString());
            Assert.DoesNotContain(Reason, raw, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Two_people_revoking_at_once_give_one_revocation()
    {
        var (first, _, id, number) = await IssuedAsync();
        var (second, _) = await api.SignedInAsync(StaffRoles.Approver);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? first : second).RevokeAsync(id, number)));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        Assert.Equal(5, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await api.QueryAsync(db => db.Revocations.CountAsync(r => r.CertificateId == id)));
        Assert.Equal(1, await api.QueryAsync(db => db.LedgerEntries.CountAsync(e => e.CertificateId == id && e.EventType == LedgerEventType.Revoked)));
        Assert.Equal(1, await api.QueryAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Revoke)));
    }

    [Fact]
    public async Task A_revoked_certificate_cannot_be_revoked_again_and_has_no_QR_or_PDF()
    {
        var (approver, _, id, number) = await IssuedAsync();
        (await approver.RevokeAsync(id, number)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await approver.RevokeAsync(id, number)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await approver.GetAsync($"/api/v1/certificates/{id}/qr.png")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await approver.GetAsync($"/api/v1/certificates/{id}/certificate.pdf")).StatusCode);
    }

    [Fact]
    public async Task Only_an_issued_certificate_can_be_revoked()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var (draft, _) = await issuer.CreateDraftAsync();
        var pending = await issuer.CreatePendingAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await approver.RevokeAsync(draft, "DEB-2026-0000001")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await approver.RevokeAsync(pending, "DEB-2026-0000001")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.RevokeAsync(Guid.NewGuid(), "DEB-2026-0000001")).StatusCode);
        Assert.Equal(CertificateStatus.Draft, await StatusAsync(draft));
    }

    [Theory]
    [InlineData(null, "right", "reason")]
    [InlineData("    a    ", "right", "reason")]
    [InlineData(Reason, null, "confirmCertificateNo")]
    [InlineData(Reason, "DEB-2026-9999999", "confirmCertificateNo")]
    public async Task Reason_and_the_right_certificate_number_are_required(string? reason, string? confirm, string field)
    {
        var (approver, _, id, number) = await IssuedAsync();

        var response = await approver.RevokeAsync(id, confirm == "right" ? number : confirm, reason);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
        Assert.Equal(CertificateStatus.Issued, await StatusAsync(id));
    }

    [Theory]
    [InlineData(StaffRoles.Issuer, HttpStatusCode.Forbidden)]
    [InlineData(StaffRoles.Auditor, HttpStatusCode.Forbidden)]
    [InlineData(StaffRoles.SuperAdmin, HttpStatusCode.OK)]
    public async Task Only_approvers_and_super_admins_revoke(string role, HttpStatusCode expected)
    {
        var (_, _, id, number) = await IssuedAsync();
        var (client, _) = await api.SignedInAsync(role);
        using var anonymous = api.CreateHttpsClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.RevokeAsync(id, number)).StatusCode);
        Assert.Equal(expected, (await client.RevokeAsync(id, number)).StatusCode);
    }
}
