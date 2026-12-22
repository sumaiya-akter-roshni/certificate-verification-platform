using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using CertVerify.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.UploadData;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>US-13: the valid rows of an upload become drafts, the reasons can be downloaded, and the drafts are sent for approval together.</summary>
public class ImportUploadTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly Guid Ssc2026 = SeedData.Exams.Single(e => e.Type == ExamType.Ssc && e.Year == 2026).Id;

    private sealed record Mistake(int RowNumber, string Column, string Message);

    private sealed record Paged<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

    private sealed record HistoryItem(DateTimeOffset OccurredAt, string? UserName, string Action, JsonElement? Details);

    private sealed record SubmitResult(int Submitted);

    private async Task<IReadOnlyList<Mistake>> MistakesAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<Paged<Mistake>>($"{Uploads}/{id}/errors?pageSize=100"))!.Items;

    private async Task<List<Certificate>> DraftsOfAsync(Guid uploadId)
    {
        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        return await db.Certificates.AsNoTracking().Where(c => c.BulkUploadId == uploadId).OrderBy(c => c.RollNo).ToListAsync();
    }

    private static async Task<string?> ProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.GetProperty("type").GetString()!.Split('/')[^1] + ": " + problem.RootElement.GetProperty("title").GetString();
    }

    [Fact]
    public async Task Importing_makes_a_draft_of_every_valid_row_and_counts_the_others()
    {
        var (issuer, user) = await api.SignedInAsync(StaffRoles.Issuer);
        string[] rolls = [DraftData.NextRoll(), DraftData.NextRoll(), DraftData.NextRoll()];
        var upload = await issuer.UploadedAsync(Csv(Row(rolls[0]), Row(gpa: "9"), Row(rolls[1]), Row(rolls[2])));

        var start = await issuer.ImportAsync(upload.Id);

        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        Assert.Equal($"{Uploads}/{upload.Id}", start.Headers.Location?.OriginalString);
        Assert.Equal("Importing", (await start.Content.ReadFromJsonAsync<Summary>())!.Status);
        var done = await issuer.ImportEndedAsync(upload.Id);
        Assert.Equal(("Completed", 3, 0, 1, user.Id), (done.Status, done.ImportedRows, done.SkippedRows, done.InvalidRows, done.UploadedById));
        Assert.NotNull(done.CompletedAt);

        var drafts = await DraftsOfAsync(upload.Id);
        Assert.Equal(rolls.Order(), drafts.Select(d => d.RollNo));
        Assert.All(drafts, d => Assert.Equal((CertificateStatus.Draft, user.Id, Ssc2026, 4.83m), (d.Status, d.CreatedById, d.ExamId, d.Gpa)));
        var rowsLeft = await issuer.GetFromJsonAsync<Paged<JsonElement>>($"{Uploads}/{upload.Id}/rows");
        Assert.Equal(0, rowsLeft!.TotalCount);
    }

    [Fact]
    public async Task Each_draft_of_an_import_has_its_own_history_and_the_import_is_in_the_audit_log()
    {
        var (issuer, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row()));

        await issuer.ImportedAsync(upload.Id);

        var draft = (await DraftsOfAsync(upload.Id))[0];
        var history = (await issuer.GetFromJsonAsync<HistoryItem[]>($"/api/v1/certificates/{draft.Id}/history"))!;
        var created = Assert.Single(history);
        Assert.Equal("Create", created.Action);
        Assert.NotNull(created.UserName);
        Assert.Equal(upload.Id, created.Details!.Value.GetProperty("bulkUploadId").GetGuid());
        Assert.Equal(draft.RollNo, created.Details!.Value.GetProperty("rollNo").GetString());

        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        var entries = await db.AuditLogs.AsNoTracking().Where(a => a.EntityId == upload.Id.ToString()).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { "BulkUpload", "Import", "ImportCompleted" }, entries.Select(e => e.Action));
        Assert.All(entries, e => Assert.Equal(user.Id, e.UserId));
        Assert.Contains("\"imported\":2", entries[^1].Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_roll_saved_after_the_preview_is_skipped_with_its_reason()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var taken = DraftData.NextRoll();
        var upload = await issuer.UploadedAsync(Csv(Row(), Row(taken)));
        await issuer.CreateDraftAsync(DraftData.Draft(taken, examId: Ssc2026));

        var done = await issuer.ImportedAsync(upload.Id);

        Assert.Equal(("Completed", 1, 1), (done.Status, done.ImportedRows, done.SkippedRows));
        Assert.Equal(new Mistake(3, "RollNo", $"SSC 2026 roll {taken} already exists."), Assert.Single(await MistakesAsync(issuer, upload.Id)));
        Assert.Single(await DraftsOfAsync(upload.Id));
    }

    [Fact]
    public async Task A_row_of_an_institute_switched_off_after_the_preview_is_skipped_with_its_reason()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var institute = new Institution { Id = Guid.NewGuid(), Eiin = "190013", Name = "Closed School", District = "Dhaka" };
        await api.TamperAsync(async db =>
        {
            db.Institutions.Add(institute);
            await db.SaveChangesAsync();
        });
        var upload = await issuer.UploadedAsync(Csv(Row(eiin: institute.Eiin), Row()));
        await api.TamperAsync(db => db.Institutions.Where(i => i.Id == institute.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false)));

        var done = await issuer.ImportedAsync(upload.Id);

        Assert.Equal((1, 1), (done.ImportedRows, done.SkippedRows));
        Assert.Equal(new Mistake(2, "EIIN", "The institute with the EIIN 190013 is not active."), Assert.Single(await MistakesAsync(issuer, upload.Id)));
    }

    [Fact]
    public async Task Only_the_person_who_uploaded_the_file_can_import_it()
    {
        var (uploader, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (other, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var upload = await uploader.UploadedAsync(Csv(Row()));

        Assert.Equal("not-creator: Only the person who uploaded this file can import it.", await ProblemAsync(await other.ImportAsync(upload.Id), HttpStatusCode.Forbidden));
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.ImportAsync(upload.Id)).StatusCode);
        Assert.Equal("Previewed", (await uploader.SummaryAsync(upload.Id)).Status);
        Assert.Empty(await DraftsOfAsync(upload.Id));
    }

    [Fact]
    public async Task A_file_is_imported_once()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row()));
        await issuer.ImportedAsync(upload.Id);

        Assert.Equal("invalid-status: This file was imported already.", await ProblemAsync(await issuer.ImportAsync(upload.Id), HttpStatusCode.Conflict));
        Assert.Single(await DraftsOfAsync(upload.Id));
    }

    [Fact]
    public async Task A_file_without_a_valid_row_cannot_be_imported()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row(gpa: "9")));

        Assert.Equal("invalid-status: No row of this file can become a draft.", await ProblemAsync(await issuer.ImportAsync(upload.Id), HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task An_upload_that_does_not_exist_cannot_be_imported_sent_or_reported()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var unknown = Guid.NewGuid();

        Assert.Equal("not-found: This upload does not exist.", await ProblemAsync(await issuer.ImportAsync(unknown), HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.NotFound, (await issuer.SubmitUploadAsync(unknown)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await issuer.GetAsync($"{Uploads}/{unknown}/errors.csv")).StatusCode);
    }

    [Fact]
    public async Task The_error_report_is_a_csv_file_with_every_reason_in_the_order_of_the_preview()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row(gpa: "9"), Row(), Row(eiin: "999999", name: "")), "class 10 \"A\".csv");
        var mistakes = await MistakesAsync(issuer, upload.Id);

        var response = await issuer.GetAsync($"{Uploads}/{upload.Id}/errors.csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("class 10 _A_-errors.csv", response.Content.Headers.ContentDisposition?.FileNameStar);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        string[] expected =
        [
            "Row,Column,Reason",
            .. mistakes.Select(m => $"{m.RowNumber},\"{m.Column}\",\"{m.Message.Replace("\"", "\"\"", StringComparison.Ordinal)}\""),
            "",
        ];
        Assert.Equal(expected, Encoding.UTF8.GetString(bytes[3..]).Split("\r\n"));
        Assert.True(mistakes.Count >= 3);
    }

    [Fact]
    public async Task The_error_report_also_has_the_rows_skipped_by_the_import()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var taken = DraftData.NextRoll();
        var upload = await issuer.UploadedAsync(Csv(Row(taken), Row(gpa: "9")));
        await issuer.CreateDraftAsync(DraftData.Draft(taken, examId: Ssc2026));
        await issuer.ImportedAsync(upload.Id);

        var lines = (await issuer.GetStringAsync($"{Uploads}/{upload.Id}/errors.csv")).TrimStart('\uFEFF').Split("\r\n");

        Assert.Equal($"2,\"RollNo\",\"SSC 2026 roll {taken} already exists.\"", lines[1]);
        Assert.StartsWith("3,\"GPA\",", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sending_an_import_sends_each_of_its_drafts_for_approval_once()
    {
        var (issuer, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row(), Row()));
        await issuer.ImportedAsync(upload.Id);
        var sentByHand = (await DraftsOfAsync(upload.Id))[0];
        Assert.True((await issuer.PostAsync($"/api/v1/certificates/{sentByHand.Id}/submit", null)).IsSuccessStatusCode);

        var response = await issuer.SubmitUploadAsync(upload.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<SubmitResult>())!.Submitted);
        var drafts = await DraftsOfAsync(upload.Id);
        Assert.All(drafts, d => Assert.Equal(CertificateStatus.PendingApproval, d.Status));
        Assert.All(drafts, d => Assert.NotNull(d.SubmittedAt));
        var other = drafts.First(d => d.Id != sentByHand.Id);
        var history = (await issuer.GetFromJsonAsync<HistoryItem[]>($"/api/v1/certificates/{other.Id}/history"))!;
        Assert.Equal(new[] { "Create", "Submit" }, history.Select(h => h.Action));
        Assert.Equal(0, (await (await issuer.SubmitUploadAsync(upload.Id)).Content.ReadFromJsonAsync<SubmitResult>())!.Submitted);

        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        Assert.Equal(3, await db.AuditLogs.CountAsync(a => a.Action == "Submit" && a.UserId == user.Id));
    }

    [Fact]
    public async Task Only_the_uploader_sends_the_drafts_of_a_finished_import()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (other, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row()));

        Assert.Equal("invalid-status: The import of this file has not finished.", await ProblemAsync(await issuer.SubmitUploadAsync(upload.Id), HttpStatusCode.Conflict));
        await issuer.ImportedAsync(upload.Id);
        Assert.Equal(
            "not-creator: Only the person who uploaded this file can send its drafts.",
            await ProblemAsync(await other.SubmitUploadAsync(upload.Id), HttpStatusCode.Forbidden));
        Assert.All(await DraftsOfAsync(upload.Id), d => Assert.Equal(CertificateStatus.Draft, d.Status));
    }

    [Fact]
    public async Task The_list_of_uploads_shows_the_counts_of_an_import()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row(gpa: "9")));
        await issuer.ImportedAsync(upload.Id);

        var list = await issuer.GetFromJsonAsync<Paged<Summary>>(Uploads);

        var listed = Assert.Single(list!.Items, u => u.Id == upload.Id);
        Assert.Equal(("Completed", 1, 0, 1), (listed.Status, listed.ImportedRows, listed.SkippedRows, listed.InvalidRows));
    }
}
