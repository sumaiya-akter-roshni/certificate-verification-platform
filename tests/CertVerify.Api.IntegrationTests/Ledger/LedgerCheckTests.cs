using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Ledger;

/// <summary>
/// US-23: the whole ledger is checked, and a change made directly in the database is found, shown and emailed.
/// Every test breaks the ledger, so each one gets its own database.
/// </summary>
public sealed class LedgerCheckTests : IAsyncLifetime
{
    private readonly ApiFactory _api = new();
    private readonly FakeEmail _email = new();
    private WebApplicationFactory<Program> _app = default!;
    private HttpClient _superAdmin = default!;
    private TestUser _superAdminUser = default!;

    public async Task InitializeAsync()
    {
        await _api.InitializeAsync();
        _app = _api.WithWebHostBuilder(web => web.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(_email)));
        (var signedIn, _superAdminUser) = await _api.SignedInAsync(StaffRoles.SuperAdmin);
        _superAdmin = _api.CreateHttpsClient(_app);
        _superAdmin.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await ((IAsyncLifetime)_api).DisposeAsync();
    }

    private async Task<List<Guid>> IssueAsync(int count)
    {
        var (issuer, _) = await _api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await _api.SignedInAsync(StaffRoles.Approver);
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var id = await issuer.CreatePendingAsync();
            (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).EnsureSuccessStatusCode();
            ids.Add(id);
        }
        return ids;
    }

    private async Task<JsonElement> CheckNowAsync()
    {
        var response = await _superAdmin.PostAsync("/api/v1/ledger/check", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private Task<JsonElement> HealthAsync() => _superAdmin.GetFromJsonAsync<JsonElement>("/api/v1/ledger/health");

    private static void AssertBroken(JsonElement answer, long sequence, LedgerProblem problem)
    {
        Assert.Equal("Broken", answer.GetProperty("status").GetString());
        Assert.Equal(problem.ToString(), answer.GetProperty("problem").GetString());
        Assert.Equal(sequence, answer.GetProperty("brokenSequence").GetInt64());
    }

    private static Task DeleteEntriesFrom(CertVerifyDbContext db, long sequence) =>
        db.LedgerEntries.Where(e => e.Sequence >= sequence).ExecuteDeleteAsync();

    [Fact]
    public async Task An_untouched_ledger_is_healthy_and_the_check_is_saved_and_audited()
    {
        Assert.Equal("NotChecked", (await HealthAsync()).GetProperty("status").GetString());
        Assert.Equal("Healthy", (await CheckNowAsync()).GetProperty("status").GetString()); // empty ledger
        await IssueAsync(3);

        var answer = await CheckNowAsync();

        Assert.Equal("Healthy", answer.GetProperty("status").GetString());
        Assert.Equal(3, answer.GetProperty("entriesChecked").GetInt64());
        Assert.Equal("Healthy", (await HealthAsync()).GetProperty("status").GetString());
        var audits = await _api.QueryAsync(db => db.AuditLogs.Where(a => a.Action == "LedgerCheck").ToListAsync());
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.Equal(_superAdminUser.Id, a.UserId));
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task A_changed_entry_is_broken_shown_and_emailed_to_active_super_admins_only()
    {
        await IssueAsync(3);
        var switchedOff = await _api.CreateUserAsync(active: false, role: StaffRoles.SuperAdmin);
        await _api.TamperLedgerAsync(db => db.LedgerEntries.Where(e => e.Sequence == 2).ExecuteUpdateAsync(s => s.SetProperty(e => e.PayloadHash, new byte[32])));

        AssertBroken(await CheckNowAsync(), 2, LedgerProblem.ChangedEntry);

        AssertBroken(await HealthAsync(), 2, LedgerProblem.ChangedEntry);
        var (to, subject, body) = Assert.Single(_email.Sent);
        Assert.Equal([_superAdminUser.Email], to);
        Assert.DoesNotContain(switchedOff.Email, to);
        Assert.Contains("#2", subject);
        Assert.Contains("the entry was changed", body);
    }

    [Fact]
    public async Task A_changed_certificate_hash_does_not_agree_with_the_ledger()
    {
        var ids = await IssueAsync(2);
        await _api.TamperAsync(db => db.Certificates.Where(c => c.Id == ids[1]).ExecuteUpdateAsync(s => s.SetProperty(c => c.CanonicalHash, new byte[32])));

        AssertBroken(await CheckNowAsync(), 2, LedgerProblem.CertificateMismatch);
    }

    [Fact]
    public async Task An_entry_deleted_from_the_end_is_found_without_any_earlier_check()
    {
        await IssueAsync(3);
        await _api.TamperLedgerAsync(db => DeleteEntriesFrom(db, 3));

        AssertBroken(await CheckNowAsync(), 3, LedgerProblem.MissingEntry);
    }

    [Fact]
    public async Task Entry_and_certificate_deleted_together_are_found_from_the_earlier_check()
    {
        var ids = await IssueAsync(3);
        await CheckNowAsync();
        await _api.TamperLedgerAsync(async db =>
        {
            await DeleteEntriesFrom(db, 3);
            await db.Certificates.Where(c => c.Id == ids[2]).ExecuteDeleteAsync();
        });

        AssertBroken(await CheckNowAsync(), 3, LedgerProblem.MissingEntry);
    }

    [Fact]
    public async Task A_chain_rewritten_to_look_right_is_found_from_the_earlier_check()
    {
        await IssueAsync(3);
        await CheckNowAsync();
        await _api.TamperLedgerAsync(async db =>
        {
            var entries = await db.LedgerEntries.AsNoTracking().OrderBy(e => e.Sequence).ToListAsync();
            var payload = Enumerable.Repeat((byte)7, 32).ToArray();
            LedgerEntry? previous = null;
            foreach (var entry in entries)
            {
                var rewritten = LedgerChain.Next(previous, entry.EventType, entry.CertificateId, entry.CertificateNo, entry.Sequence == 1 ? payload : entry.PayloadHash, entry.CreatedAt);
                await db.LedgerEntries.Where(e => e.Sequence == entry.Sequence).ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.PayloadHash, rewritten.PayloadHash).SetProperty(e => e.PreviousHash, rewritten.PreviousHash).SetProperty(e => e.EntryHash, rewritten.EntryHash));
                previous = rewritten;
            }
            await db.Certificates.Where(c => c.Id == entries[0].CertificateId).ExecuteUpdateAsync(s => s.SetProperty(c => c.CanonicalHash, payload));
        });

        AssertBroken(await CheckNowAsync(), 3, LedgerProblem.HistoryRewritten);
    }

    [Fact]
    public async Task A_certificate_set_to_revoked_without_a_ledger_event_is_found()
    {
        var ids = await IssueAsync(1);
        await _api.QueryAsync(db => db.Certificates.Where(c => c.Id == ids[0]).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Revoked)));

        AssertBroken(await CheckNowAsync(), 2, LedgerProblem.MissingEntry);
    }

    [Fact]
    public async Task The_daily_run_has_no_user_and_a_mail_failure_does_not_hide_the_result()
    {
        await IssueAsync(1);
        await _api.TamperLedgerAsync(db => DeleteEntriesFrom(db, 1));
        _email.Fails = true;

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var check = await scope.ServiceProvider.GetRequiredService<CheckLedgerHandler>().HandleAsync(checkedById: null);
            Assert.False(check.IsHealthy);
        }

        AssertBroken(await HealthAsync(), 1, LedgerProblem.MissingEntry);
        Assert.Null(await _api.QueryAsync(db => db.LedgerChecks.Select(c => c.CheckedById).SingleAsync()));
        Assert.False(await _api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "LedgerCheck")));
    }

    [Fact]
    public async Task Only_auditors_see_the_health_and_only_super_admins_run_the_check()
    {
        var (auditor, _) = await _api.SignedInAsync(StaffRoles.Auditor);
        var (approver, _) = await _api.SignedInAsync(StaffRoles.Approver);
        using var anonymous = _api.CreateHttpsClient();

        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync("/api/v1/ledger/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync("/api/v1/ledger/check", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync("/api/v1/ledger/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/ledger/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/v1/ledger/check", null)).StatusCode);
    }

    private sealed class FakeEmail : IEmailSender
    {
        public ConcurrentQueue<(IReadOnlyCollection<string> To, string Subject, string Body)> Sent { get; } = new();

        public bool Fails { get; set; }

        public Task SendAsync(IReadOnlyCollection<string> to, string subject, string body, CancellationToken cancellationToken = default)
        {
            if (Fails)
            {
                throw new InvalidOperationException("Mail server is down.");
            }
            Sent.Enqueue((to, subject, body));
            return Task.CompletedTask;
        }
    }
}
