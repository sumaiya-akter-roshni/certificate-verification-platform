using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Auditing;

/// <summary>US-24: an Auditor filters and exports the audit log. US-09: staff see the history of a certificate.</summary>
public class AuditLogTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/v1/audit-logs";

    private async Task<(TestUser Issuer, TestUser Approver, Guid Id, string Number)> IssuedAsync(object? draft = null)
    {
        var (issuer, issuerUser) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(draft);
        return (issuerUser, approverUser, id, await approver.ApproveAsync(id));
    }

    private async Task<HttpClient> AuditorAsync() => (await api.SignedInAsync(StaffRoles.Auditor)).Client;

    private static async Task<List<JsonElement>> ItemsAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<JsonElement>($"{Url}?pageSize=100&{query}")).GetProperty("items").EnumerateArray().ToList();

    private static IEnumerable<string?> Actions(IEnumerable<JsonElement> items) => items.Select(i => i.GetProperty("action").GetString());

    private static string Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(6)).DateTime).ToString("yyyy-MM-dd");

    [Fact]
    public async Task An_entry_says_who_did_what_to_which_certificate_when_and_from_where()
    {
        var (_, approver, id, number) = await IssuedAsync();

        var items = await ItemsAsync(await AuditorAsync(), $"certificateNo={number}&action=Approve");

        var item = Assert.Single(items);
        Assert.Equal(approver.Id, item.GetProperty("userId").GetGuid());
        Assert.Equal(approver.Email, item.GetProperty("userEmail").GetString());
        Assert.Equal("Test Staff", item.GetProperty("userName").GetString());
        Assert.Equal("Certificate", item.GetProperty("entityType").GetString());
        Assert.Equal(id.ToString(), item.GetProperty("entityId").GetString());
        Assert.Equal(number, item.GetProperty("certificateNo").GetString());
        Assert.Equal(number, item.GetProperty("details").GetProperty("certificateNo").GetString());
        Assert.InRange(item.GetProperty("occurredAt").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);
        Assert.True(item.TryGetProperty("ipAddress", out _));
    }

    [Fact]
    public async Task Every_filter_works_alone_and_together()
    {
        var (issuer, approver, _, number) = await IssuedAsync();
        await IssuedAsync();
        var auditor = await AuditorAsync();

        Assert.Equal(["Approve", "Submit", "Create"], Actions(await ItemsAsync(auditor, $"certificateNo={number}")));
        Assert.Equal(["Approve", "Submit", "Create"], Actions(await ItemsAsync(auditor, $"certificateNo=%20{number.ToLowerInvariant()}")));
        Assert.All(await ItemsAsync(auditor, "action=approve"), i => Assert.Equal("Approve", i.GetProperty("action").GetString()));
        Assert.Equal(["Submit", "Create", "Login"], Actions(await ItemsAsync(auditor, $"user={issuer.Email}")));
        Assert.NotEmpty(await ItemsAsync(auditor, "user=test%20staff"));
        Assert.Equal(["Create"], Actions(await ItemsAsync(auditor, $"user={issuer.Email}&action=Create&certificateNo={number}&from={Today}&to={Today}")));
        Assert.Empty(await ItemsAsync(auditor, $"user={approver.Email}&action=Create"));
        Assert.Empty(await ItemsAsync(auditor, "certificateNo=DEB-2026-9999999"));
        Assert.Empty(await ItemsAsync(auditor, "user=%25")); // a sign that means "anything" in SQL
        Assert.Empty(await ItemsAsync(auditor, "to=2020-01-01"));
        Assert.Empty(await ItemsAsync(auditor, "from=2999-01-01"));
    }

    [Fact]
    public async Task Days_are_days_in_Bangladesh()
    {
        var auditor = await AuditorAsync();
        await api.QueryAsync(async db =>
        {
            foreach (var at in new[] { "2025-03-09T17:59:59Z", "2025-03-09T18:00:00Z", "2025-03-10T17:59:59Z", "2025-03-10T18:00:00Z" })
            {
                db.AuditLogs.Add(new() { Action = "LedgerCheck", EntityType = "Ledger", EntityId = at, OccurredAt = DateTimeOffset.Parse(at) });
            }
            return await db.SaveChangesAsync();
        });

        var items = await ItemsAsync(auditor, "from=2025-03-10&to=2025-03-10");

        Assert.Equal(["2025-03-10T17:59:59Z", "2025-03-09T18:00:00Z"], items.Select(i => i.GetProperty("entityId").GetString()));
    }

    [Fact]
    public async Task The_list_comes_in_pages_newest_first()
    {
        await IssuedAsync();
        var auditor = await AuditorAsync();

        var first = await auditor.GetFromJsonAsync<JsonElement>($"{Url}?page=1&pageSize=2&to={Today}");
        var second = await auditor.GetFromJsonAsync<JsonElement>($"{Url}?page=2&pageSize=2&to={Today}");

        var ids = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetInt64()).ToList();
        Assert.Equal(4, ids.Distinct().Count());
        Assert.Equal(ids.OrderDescending(), ids);
        Assert.True(first.GetProperty("totalCount").GetInt32() >= 4);
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync($"{Url}?page={int.MaxValue}")).StatusCode);
    }

    [Theory]
    [InlineData("action=Nonsense", "action")]
    [InlineData("from=2026-02-01&to=2026-01-01", "to")]
    [InlineData("from=0001-01-01", "from")]
    public async Task A_filter_that_makes_no_sense_is_refused(string query, string field)
    {
        var auditor = await AuditorAsync();

        foreach (var url in new[] { Url, $"{Url}.csv" })
        {
            var response = await auditor.GetAsync($"{url}?{query}");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
            Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await auditor.GetAsync($"{Url}?from=yesterday")).StatusCode);
    }

    [Fact]
    public async Task The_CSV_has_the_same_rows_is_safe_to_open_and_is_itself_logged()
    {
        var (issuer, _, _, number) = await IssuedAsync();
        await api.QueryAsync(db => db.Users.Where(u => u.Id == issuer.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.FullName, "=HYPERLINK(\"https://evil.test\")")));
        var auditor = await AuditorAsync();

        var response = await auditor.GetAsync($"{Url}.csv?certificateNo={number}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("audit-log", response.Content.Headers.ContentDisposition!.ToString());
        Assert.True(response.Headers.CacheControl!.NoStore);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]); // so Excel shows Bangla names correctly
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length); // head, Approve, Submit, Create
        Assert.StartsWith("\"Time (Bangladesh)\",\"Name\",\"Email\",\"Action\"", lines[0]);
        Assert.Contains("\"'=HYPERLINK(\"\"https://evil.test\"\")\"", lines[2]);
        Assert.All(lines[1..], line => Assert.Contains(number, line));

        var exports = await ItemsAsync(auditor, "action=Export");
        Assert.Single(exports, e => e.GetProperty("details").GetProperty("certificateNo").GetString() == number);
    }

    [Fact]
    public async Task A_long_log_is_exported_completely_and_in_order()
    {
        await api.QueryAsync(db =>
        {
            db.AuditLogs.AddRange(Enumerable.Range(0, 1203).Select(n => new Domain.Auditing.AuditLog
            {
                Action = "KeyRotation", EntityType = "SigningKey", EntityId = $"k{n:D4}", OccurredAt = DateTimeOffset.UtcNow,
            }));
            return db.SaveChangesAsync();
        });

        var csv = await (await AuditorAsync()).GetStringAsync($"{Url}.csv?action=KeyRotation");

        var records = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries)[1..].Select(line => line.Split(',')[5].Trim('"'));
        Assert.Equal(Enumerable.Range(0, 1203).Reverse().Select(n => $"k{n:D4}"), records);
    }

    [Fact]
    public async Task Downloads_of_QR_and_PDF_are_logged()
    {
        var (issuer, user) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await issuer.GetAsync($"/api/v1/certificates/{id}/qr.png")).StatusCode); // nothing was downloaded
        var number = await approver.ApproveAsync(id);

        (await issuer.GetAsync($"/api/v1/certificates/{id}/qr.png")).EnsureSuccessStatusCode();
        (await issuer.GetAsync($"/api/v1/certificates/{id}/certificate.pdf")).EnsureSuccessStatusCode();

        var items = await ItemsAsync(await AuditorAsync(), $"certificateNo={number}&action=Download");
        Assert.Equal(["Pdf", "Qr"], items.Select(i => i.GetProperty("details").GetProperty("file").GetString()));
        Assert.All(items, i => Assert.Equal(user.Id, i.GetProperty("userId").GetGuid()));
    }

    [Theory]
    [InlineData(StaffRoles.Issuer, HttpStatusCode.Forbidden)]
    [InlineData(StaffRoles.Approver, HttpStatusCode.Forbidden)]
    [InlineData(StaffRoles.Auditor, HttpStatusCode.OK)]
    [InlineData(StaffRoles.SuperAdmin, HttpStatusCode.OK)]
    public async Task Only_auditors_and_super_admins_read_the_log(string role, HttpStatusCode expected)
    {
        var (client, _) = await api.SignedInAsync(role);
        using var anonymous = api.CreateHttpsClient();

        foreach (var url in new[] { Url, $"{Url}.csv" })
        {
            Assert.Equal(expected, (await client.GetAsync($"{url}?action=Reject")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
        }
    }

    [Fact]
    public async Task Every_role_sees_the_history_of_a_certificate_oldest_first_without_private_values()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        (await approver.PostAsJsonAsync($"/api/v1/certificates/{id}/reject", new { reason = "Check the GPA" })).EnsureSuccessStatusCode();
        (await issuer.PostAsync($"/api/v1/certificates/{id}/submit", null)).EnsureSuccessStatusCode();
        var number = await approver.ApproveAsync(id);
        (await approver.RevokeAsync(id, number, "Wrong student")).EnsureSuccessStatusCode();

        foreach (var role in new[] { StaffRoles.Issuer, StaffRoles.Approver, StaffRoles.Auditor, StaffRoles.SuperAdmin })
        {
            var (client, _) = await api.SignedInAsync(role);
            var raw = await client.GetStringAsync($"/api/v1/certificates/{id}/history");

            var items = JsonDocument.Parse(raw).RootElement.EnumerateArray().ToList();
            Assert.Equal(["Create", "Submit", "Reject", "Submit", "Approve", "Revoke"], Actions(items));
            Assert.Equal("Check the GPA", items[2].GetProperty("details").GetProperty("reason").GetString());
            Assert.True(items[5].GetProperty("details").GetProperty("ledgerSequence").GetInt64() > 0);
            Assert.All(items, i => Assert.Equal("Test Staff", i.GetProperty("userName").GetString()));
            foreach (var secret in new[] { "Father A", "Mother A", "2122334455", "2009-01-01", "ipAddress" })
            {
                Assert.DoesNotContain(secret, raw, StringComparison.Ordinal);
            }
        }

        Assert.Equal(HttpStatusCode.NotFound, (await issuer.GetAsync($"/api/v1/certificates/{Guid.NewGuid()}/history")).StatusCode);
    }
}
