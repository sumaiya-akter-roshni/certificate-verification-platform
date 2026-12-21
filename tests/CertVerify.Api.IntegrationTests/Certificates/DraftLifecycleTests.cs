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

/// <summary>US-04 (edit or delete a draft) and US-05 (submit for approval).</summary>
public class DraftLifecycleTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static HttpRequestMessage Put(Guid id, object body, string? etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/certificates/{id}") { Content = JsonContent.Create(body) };
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
        return request;
    }

    private static async Task<string?> ProblemTypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString()?.Replace("https://verify.example/errors/", "", StringComparison.Ordinal);

    [Fact]
    public async Task Get_returns_the_full_record_with_an_ETag()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, etag) = await client.CreateDraftAsync();

        var response = await client.GetAsync($"/api/v1/certificates/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(etag, response.Headers.ETag?.Tag);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", body.GetProperty("status").GetString());
        Assert.Equal("SSC 2025", body.GetProperty("examName").GetString());
        Assert.Equal("Father A", body.GetProperty("fatherName").GetString());
        Assert.Equal("Test Staff", body.GetProperty("createdByName").GetString());
        Assert.Equal(user.Id, body.GetProperty("createdById").GetGuid());
    }

    [Fact]
    public async Task Unknown_id_is_404()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Auditor);

        var response = await client.GetAsync($"/api/v1/certificates/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Creator_edits_a_draft_and_the_change_is_audited()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = NextRoll();
        var (id, etag) = await client.CreateDraftAsync(Draft(roll, gpa: 4.50m));

        var response = await client.SendAsync(Put(id, Draft(roll, gpa: 4.75m, studentName: "Student Fixed"), etag));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(etag, response.Headers.ETag?.Tag);
        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        Assert.Equal(4.75m, saved.Gpa);
        Assert.Equal("Student Fixed", saved.StudentName);
        Assert.NotNull(saved.UpdatedAt);

        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Update));
        Assert.Equal(user.Id, audit.UserId);
        var changes = JsonDocument.Parse(audit.Details!).RootElement.GetProperty("changes");
        Assert.Equal("4.50", changes.GetProperty("gpa").GetProperty("from").GetString());
        Assert.Equal("4.75", changes.GetProperty("gpa").GetProperty("to").GetString());
        Assert.True(changes.TryGetProperty("studentName", out _));
        Assert.False(changes.TryGetProperty("rollNo", out _));
    }

    [Fact]
    public async Task The_audit_log_says_that_a_private_field_changed_but_never_its_values()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = NextRoll();
        var (id, etag) = await client.CreateDraftAsync(Draft(roll));
        var edited = new
        {
            examId = Ssc2025, institutionId = Institution, rollNo = roll, registrationNo = "9988776655", studentGroup = "Science", gpa = 4.75m,
            studentName = "Student A", fatherName = "New Father", motherName = "New Mother", dateOfBirth = "2010-02-02",
        };

        (await client.SendAsync(Put(id, edited, etag))).EnsureSuccessStatusCode();

        var details = await api.QueryAsync(db => db.AuditLogs.Where(a => a.EntityId == id.ToString()).Select(a => a.Details).ToListAsync());
        var changes = JsonDocument.Parse(details.Single(d => d!.Contains("changes", StringComparison.Ordinal))!).RootElement.GetProperty("changes");
        Assert.Equal(["dateOfBirth", "fatherName", "motherName", "registrationNo"], changes.EnumerateObject().Select(c => c.Name).Order());
        foreach (var secret in new[] { "9988776655", "2122334455", "Father", "Mother", "2010-02-02", "2009-01-01" })
        {
            Assert.DoesNotContain(details, d => d!.Replace("fatherName", "").Replace("motherName", "").Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task Edit_without_If_Match_is_428()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, _) = await client.CreateDraftAsync();

        var response = await client.SendAsync(Put(id, Draft(), etag: null));

        Assert.Equal((HttpStatusCode)428, response.StatusCode);
    }

    [Fact]
    public async Task Edit_with_an_old_ETag_is_412_and_changes_nothing()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = NextRoll();
        var (id, firstETag) = await client.CreateDraftAsync(Draft(roll));
        var first = await client.SendAsync(Put(id, Draft(roll, gpa: 3.00m), firstETag));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await client.SendAsync(Put(id, Draft(roll, gpa: 2.00m), firstETag));

        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("version-mismatch", await ProblemTypeAsync(stale));
        Assert.Equal(3.00m, (await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id))).Gpa);
    }

    [Fact]
    public async Task Another_issuer_cannot_edit_delete_or_submit()
    {
        var (owner, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (other, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, etag) = await owner.CreateDraftAsync();

        var edit = await other.SendAsync(Put(id, Draft(), etag));
        var delete = await other.DeleteAsync($"/api/v1/certificates/{id}");
        var submit = await other.PostAsync($"/api/v1/certificates/{id}/submit", null);

        Assert.All([edit, delete, submit], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal("not-creator", await ProblemTypeAsync(edit));
    }

    [Fact]
    public async Task Edit_to_a_roll_that_another_certificate_uses_is_409()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var takenRoll = NextRoll();
        await client.CreateDraftAsync(Draft(takenRoll));
        var (id, etag) = await client.CreateDraftAsync();

        var response = await client.SendAsync(Put(id, Draft(takenRoll), etag));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("duplicate-roll", await ProblemTypeAsync(response));
    }

    [Fact]
    public async Task Edit_with_a_wrong_field_is_422()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, etag) = await client.CreateDraftAsync();

        var response = await client.SendAsync(Put(id, Draft(gpa: 6m), etag));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Creator_deletes_a_draft()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, _) = await client.CreateDraftAsync();

        var response = await client.DeleteAsync($"/api/v1/certificates/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await api.QueryAsync(db => db.Certificates.AnyAsync(c => c.Id == id)));
        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Delete));
        Assert.Equal(user.Id, audit.UserId);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/v1/certificates/{id}")).StatusCode);
    }

    [Fact]
    public async Task Submitted_draft_goes_to_the_queue_and_is_locked()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, etag) = await client.CreateDraftAsync();

        var submit = await client.PostAsync($"/api/v1/certificates/{id}/submit", null);

        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        Assert.Equal("PendingApproval", (await submit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        Assert.Equal(CertificateStatus.PendingApproval, saved.Status);
        Assert.NotNull(saved.SubmittedAt);
        Assert.True(await api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Submit && a.UserId == user.Id)));

        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var queue = await approver.GetFromJsonAsync<JsonElement>("/api/v1/certificates?status=PendingApproval&pageSize=100");
        Assert.Contains(queue.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);

        var currentETag = (await client.GetAsync($"/api/v1/certificates/{id}")).Headers.ETag!.Tag;
        var edit = await client.SendAsync(Put(id, Draft(), currentETag));
        var delete = await client.DeleteAsync($"/api/v1/certificates/{id}");
        var again = await client.PostAsync($"/api/v1/certificates/{id}/submit", null);
        Assert.All([edit, delete, again], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal("Certificate is PendingApproval, not Draft.", (await edit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.NotEqual(etag, currentETag);
    }

    [Fact]
    public async Task Approver_cannot_submit()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var (id, _) = await issuer.CreateDraftAsync();

        var response = await approver.PostAsync($"/api/v1/certificates/{id}/submit", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_and_rejects_unknown_status()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (id, _) = await client.CreateDraftAsync();

        var drafts = await client.GetFromJsonAsync<JsonElement>("/api/v1/certificates?status=draft&pageSize=100");
        var unknown = await client.GetAsync("/api/v1/certificates?status=Lost");

        Assert.All(drafts.GetProperty("items").EnumerateArray(), item => Assert.Equal("Draft", item.GetProperty("status").GetString()));
        Assert.Contains(drafts.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
    }
}
