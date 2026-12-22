using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.BatchData;
using static CertVerify.Api.IntegrationTests.Support.UploadData;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>
/// US-14: an Approver approves every certificate of a batch that waits for approval with one action. Each one is
/// still approved, numbered, signed and written to the ledger on its own, and nobody approves what they created.
/// </summary>
public class BatchApprovalTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Approve_all_issues_every_waiting_certificate_of_the_batch_each_signed_on_its_own()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.PendingBatchAsync(3, "class 10.csv");

        var listed = (await approver.BatchesAsync()).Items.Single(b => b.Id == id);
        Assert.Equal(("class 10.csv", 3, 0), (listed.FileName, listed.PendingRows, listed.OwnRows));
        Assert.Null(listed.Approval);

        var start = await approver.ApproveBatchAsync(id);

        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        Assert.Equal($"/api/v1/bulk-uploads/{id}/approval", start.Headers.Location?.OriginalString);
        var started = (await start.Content.ReadFromJsonAsync<Approval>())!;
        Assert.Equal(("Approving", 3, 0, 0, approverUser.Id, id), (started.Status, started.TotalRows, started.ApprovedRows, started.SkippedRows, started.ApproverId, started.BulkUploadId));

        var done = await approver.ApprovalEndedAsync(id);
        Assert.Equal(("Completed", 3, 3, 0), (done.Status, done.TotalRows, done.ApprovedRows, done.SkippedRows));
        Assert.NotNull(done.CompletedAt);

        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        var issued = await db.Certificates.AsNoTracking().Where(c => c.BulkUploadId == id).ToListAsync();
        Assert.Equal(3, issued.Count);
        Assert.All(issued, c => Assert.Equal((CertificateStatus.Issued, (Guid?)approverUser.Id, 64), (c.Status, c.ApprovedById, c.Signature!.Length)));
        Assert.Equal(3, issued.Select(c => c.CertificateNo).Distinct().Count());
        Assert.Equal(3, issued.Select(c => Convert.ToHexString(c.Signature!)).Distinct().Count());
        Assert.Equal(3, issued.Select(c => c.VerificationToken).Distinct().Count());

        var ids = issued.Select(c => c.Id).ToList();
        var ledger = await db.LedgerEntries.AsNoTracking().Where(e => ids.Contains(e.CertificateId)).ToListAsync();
        Assert.Equal(3, ledger.Count);
        Assert.All(ledger, e => Assert.Equal(LedgerEventType.Issued, e.EventType));
        Assert.All(ledger, e => Assert.Equal(issued.Single(c => c.Id == e.CertificateId).CanonicalHash, e.PayloadHash));

        var approvals = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "Approve" && ids.Select(i => i.ToString()).Contains(a.EntityId!)).ToListAsync();
        Assert.Equal(3, approvals.Count);
        Assert.All(approvals, a => Assert.Equal(approverUser.Id, a.UserId));
        Assert.All(approvals, a => Assert.Equal(id, JsonDocument.Parse(a.Details!).RootElement.GetProperty("bulkUploadId").GetGuid()));
        var entries = await db.AuditLogs.AsNoTracking().Where(a => a.EntityId == id.ToString()).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { "BulkUpload", "Import", "ImportCompleted", "ApproveBatch", "ApproveBatchCompleted" }, entries.Select(e => e.Action));
        Assert.All(entries.Skip(3), e => Assert.Equal(approverUser.Id, e.UserId));
        Assert.Contains("\"approved\":3", entries[^1].Details);

        var anyone = api.CreateHttpsClient();
        foreach (var certificate in issued)
        {
            var answer = await anyone.GetFromJsonAsync<JsonElement>($"/api/v1/public/verify/{certificate.VerificationToken}");
            Assert.Equal("Authentic", answer.GetProperty("result").GetString());
        }

        Assert.DoesNotContain((await approver.BatchesAsync()).Items, b => b.Id == id);
    }

    [Fact]
    public async Task The_certificates_that_the_Approver_created_are_skipped_and_counted()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.PendingBatchAsync(3);
        var own = await api.QueryAsync(db => db.Certificates.Where(c => c.BulkUploadId == id).OrderBy(c => c.RollNo).Select(c => c.Id).FirstAsync());
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == own).ExecuteUpdateAsync(s => s.SetProperty(c => c.CreatedById, approverUser.Id)));

        var listed = (await approver.BatchesAsync()).Items.Single(b => b.Id == id);
        Assert.Equal((3, 1), (listed.PendingRows, listed.OwnRows));

        var done = await approver.ApprovedBatchAsync(id);

        Assert.Equal(("Completed", 2, 2, 1), (done.Status, done.TotalRows, done.ApprovedRows, done.SkippedRows));
        var left = await api.QueryAsync(db => db.Certificates.AsNoTracking().SingleAsync(c => c.Id == own));
        Assert.Equal((CertificateStatus.PendingApproval, (Guid?)null), (left.Status, left.ApprovedById));
        var stillWaiting = (await approver.BatchesAsync()).Items.Single(b => b.Id == id);
        Assert.Equal((1, 1), (stillWaiting.PendingRows, stillWaiting.OwnRows));
    }

    [Fact]
    public async Task An_Approver_who_created_every_waiting_certificate_cannot_approve_the_batch()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var id = await admin.PendingBatchAsync(2);

        Assert.Equal((2, 2), ((await admin.BatchesAsync()).Items.Single(b => b.Id == id) is var b ? (b.PendingRows, b.OwnRows) : default));
        var refused = await admin.ApproveBatchAsync(id);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("You created every certificate of this batch that waits for approval, so another Approver must approve them.", await TitleAsync(refused));

        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        Assert.Equal(("Completed", 2), (await approver.ApprovedBatchAsync(id) is var done ? (done.Status, done.ApprovedRows) : default));
    }

    [Fact]
    public async Task A_batch_with_nothing_waiting_for_approval_is_refused()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row()));
        await issuer.ImportedAsync(upload.Id); // drafts, not sent for approval

        var refused = await approver.ApproveBatchAsync(upload.Id);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("https://verify.example/errors/invalid-status", await TypeAsync(refused));
        Assert.Equal("No certificate of this batch is waiting for approval.", await TitleAsync(refused));
        Assert.DoesNotContain((await approver.BatchesAsync()).Items, b => b.Id == upload.Id);
        var notYet = await approver.GetAsync($"{Uploads}/{upload.Id}/approval");
        Assert.Equal(HttpStatusCode.NotFound, notYet.StatusCode);
        Assert.Equal("This batch has not been approved yet.", await TitleAsync(notYet));
    }

    [Fact]
    public async Task An_unknown_upload_is_not_found()
    {
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var unknown = Guid.NewGuid();

        foreach (var response in new[] { await approver.ApproveBatchAsync(unknown), await approver.GetAsync($"{Uploads}/{unknown}/approval") })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("This upload does not exist.", await TitleAsync(response));
        }
    }

    [Fact]
    public async Task Only_an_Approver_or_a_Super_Admin_sees_and_approves_batches()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (auditor, _) = await api.SignedInAsync(StaffRoles.Auditor);
        var id = await issuer.PendingBatchAsync(1);

        foreach (var client in new[] { issuer, auditor })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.ApproveBatchAsync(id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Uploads}/batches")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Uploads}/{id}/approval")).StatusCode);
        }

        Assert.Equal(1, await api.QueryAsync(db => db.Certificates.CountAsync(c => c.BulkUploadId == id && c.Status == CertificateStatus.PendingApproval)));
    }

    [Fact]
    public async Task The_certificate_list_shows_only_the_certificates_of_one_batch_when_asked()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.PendingBatchAsync(2);
        await issuer.PendingBatchAsync(1);

        var list = await approver.GetFromJsonAsync<JsonElement>($"/api/v1/certificates?status=PendingApproval&bulkUploadId={id}");

        Assert.Equal(2, list.GetProperty("totalCount").GetInt32());
        var rolls = await api.QueryAsync(db => db.Certificates.Where(c => c.BulkUploadId == id).Select(c => c.RollNo).ToListAsync());
        Assert.Equal(rolls.Order(), list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("rollNo").GetString()).Order());
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private static async Task<string?> TypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString();
}
