using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Ledger;

/// <summary>
/// ADR-0012: the end of the ledger is public, so a copy can be kept where nobody with the database can change it.
/// Every test needs its own ledger, so each one gets its own database.
/// </summary>
public sealed class PublishedLedgerTests : IAsyncLifetime
{
    private const string Head = "/api/v1/public/ledger/head";

    private readonly ApiFactory _api = new();
    private HttpClient _superAdmin = default!;
    private HttpClient _anyone = default!;

    public async Task InitializeAsync()
    {
        await _api.InitializeAsync();
        (_superAdmin, _) = await _api.SignedInAsync(StaffRoles.SuperAdmin);
        _anyone = _api.CreateHttpsClient();
    }

    public Task DisposeAsync() => ((IAsyncLifetime)_api).DisposeAsync();

    private async Task IssueAsync(int count)
    {
        var (issuer, _) = await _api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await _api.SignedInAsync(StaffRoles.Approver);
        for (var i = 0; i < count; i++)
        {
            await approver.ApproveAsync(await issuer.CreatePendingAsync());
        }
    }

    private async Task CheckNowAsync() => (await _superAdmin.PostAsync("/api/v1/ledger/check", null)).EnsureSuccessStatusCode();

    private static Task AddCheckAsync(CertVerifyDbContext db, DateTimeOffset checkedAt, long entries)
    {
        db.LedgerChecks.Add(new LedgerCheck { CheckedAt = checkedAt, EntriesChecked = entries, LastEntryHash = new byte[32] });
        return db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_end_of_the_ledger_is_the_last_entry_of_the_last_healthy_check()
    {
        await IssueAsync(2);
        Assert.Equal(HttpStatusCode.NotFound, (await _anyone.GetAsync(Head)).StatusCode);
        await CheckNowAsync();
        await IssueAsync(1); // not checked yet, so not published yet

        var response = await _anyone.GetAsync(Head);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var head = await response.Content.ReadFromJsonAsync<JsonElement>();
        var second = await _api.QueryAsync(db => db.LedgerEntries.SingleAsync(e => e.Sequence == 2));
        Assert.Equal(["checkedAt", "sequence", "entryHash"], head.EnumerateObject().Select(p => p.Name));
        Assert.Equal(2, head.GetProperty("sequence").GetInt64());
        Assert.Equal(Convert.ToHexStringLower(second.EntryHash), head.GetProperty("entryHash").GetString());
    }

    [Fact]
    public async Task One_entry_shows_its_hash_and_nothing_else()
    {
        await IssueAsync(1);

        var entry = await _anyone.GetFromJsonAsync<JsonElement>("/api/v1/public/ledger/entries/1");

        var stored = await _api.QueryAsync(db => db.LedgerEntries.SingleAsync());
        Assert.Equal(["sequence", "entryHash"], entry.EnumerateObject().Select(p => p.Name));
        Assert.Equal(Convert.ToHexStringLower(stored.EntryHash), entry.GetProperty("entryHash").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await _anyone.GetAsync("/api/v1/public/ledger/entries/2")).StatusCode);
    }

    [Fact]
    public async Task A_broken_ledger_publishes_no_new_end()
    {
        await IssueAsync(2);
        await CheckNowAsync();
        var healthy = await _anyone.GetStringAsync(Head);
        await _api.TamperLedgerAsync(db => db.LedgerEntries.Where(e => e.Sequence == 1).ExecuteUpdateAsync(s => s.SetProperty(e => e.PayloadHash, new byte[32])));

        await CheckNowAsync();

        Assert.Equal(healthy, await _anyone.GetStringAsync(Head));
    }

    /// <summary>The application may add checks, so someone with its database login could add one that says "healthy" for years.</summary>
    [Fact]
    public async Task A_check_from_the_future_is_not_believed()
    {
        await IssueAsync(1);
        await CheckNowAsync();
        var real = await _anyone.GetStringAsync(Head);
        await _api.QueryAsync(async db =>
        {
            await AddCheckAsync(db, DateTimeOffset.UtcNow.AddYears(5), entries: 1000);
            return 0;
        });

        Assert.Equal(real, await _anyone.GetStringAsync(Head));
        var health = await _superAdmin.GetFromJsonAsync<JsonElement>("/api/v1/ledger/health");
        Assert.Equal(1, health.GetProperty("entriesChecked").GetInt64());
        await CheckNowAsync();
        health = await _superAdmin.GetFromJsonAsync<JsonElement>("/api/v1/ledger/health");
        Assert.Equal("Healthy", health.GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_running_API_checks_the_ledger_by_itself_when_the_last_night_was_missed()
    {
        await IssueAsync(1);
        await _api.QueryAsync(async db =>
        {
            await AddCheckAsync(db, DateTimeOffset.UtcNow.AddDays(-2), entries: 0);
            return 0;
        });
        await using var app = _api.WithWebHostBuilder(web => web.UseSetting("Ledger:CheckEveryNight", "true"));
        using var client = _api.CreateHttpsClient(app);

        LedgerCheck? check = null;
        for (var i = 0; i < 100 && check is null; i++)
        {
            await Task.Delay(100);
            check = await _api.QueryAsync(db => db.LedgerChecks.AsNoTracking().SingleOrDefaultAsync(c => c.EntriesChecked == 1));
        }

        Assert.NotNull(check);
        Assert.True(check.IsHealthy);
        Assert.Null(check.CheckedById);
    }
}
