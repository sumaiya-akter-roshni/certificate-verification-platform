using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Ledger;

/// <summary>
/// S14, US-26: after a healthy check, every finished day gets a Merkle root that anyone can read and nobody can change.
/// A day is finished only after midnight in Dhaka, so most tests run the check with a clock two days ahead.
/// </summary>
public sealed class DailyRootsTests : IAsyncLifetime
{
    private const string Roots = "/api/v1/public/ledger/roots";

    private readonly ApiFactory _api = new();
    private HttpClient _anyone = default!;

    public async Task InitializeAsync()
    {
        await _api.InitializeAsync();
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

    /// <summary>The nightly check, as it runs two days from now.</summary>
    private async Task<LedgerCheck> CheckLaterAsync()
    {
        await using var later = _api.WithWebHostBuilder(web => web.ConfigureTestServices(
            services => services.AddSingleton<TimeProvider>(new ShiftedClock(TimeSpan.FromDays(2)))));
        await using var scope = later.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CheckLedgerHandler>().HandleAsync(checkedById: null);
    }

    private Task<JsonElement> ReadRootsAsync() => _anyone.GetFromJsonAsync<JsonElement>(Roots);

    [Fact]
    public async Task A_finished_day_gets_the_root_of_its_entries_and_anyone_can_read_it()
    {
        await IssueAsync(3);

        await CheckLaterAsync();
        var response = await _anyone.GetAsync(Roots);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>();
        var entries = await _api.QueryAsync(db => db.LedgerEntries.AsNoTracking().OrderBy(e => e.Sequence).ToListAsync());
        var days = entries.GroupBy(e => BoardCalendar.Today(e.CreatedAt)).OrderByDescending(d => d.Key).ToList();
        Assert.Equal(days.Count, page.GetProperty("totalCount").GetInt32());
        var newest = page.GetProperty("items")[0];
        Assert.Equal(["day", "rootHash", "firstSequence", "lastSequence", "entryCount"], newest.EnumerateObject().Select(p => p.Name));
        Assert.Equal(days[0].Key.ToString("yyyy-MM-dd"), newest.GetProperty("day").GetString());
        Assert.Equal(days[0].Count(), newest.GetProperty("entryCount").GetInt32());
        Assert.Equal(3, newest.GetProperty("lastSequence").GetInt64());
        var expected = MerkleRootCalculator.Calculate(days[0].Select(e => e.EntryHash));
        Assert.Equal(Convert.ToHexStringLower(expected), newest.GetProperty("rootHash").GetString());
    }

    [Fact]
    public async Task A_day_is_published_once()
    {
        await IssueAsync(1);

        await CheckLaterAsync();
        await CheckLaterAsync();

        Assert.Equal(1, await _api.QueryAsync(db => db.MerkleRoots.CountAsync()));
    }

    [Fact]
    public async Task Today_is_not_finished_so_check_now_publishes_nothing()
    {
        await IssueAsync(1);
        var (superAdmin, _) = await _api.SignedInAsync(StaffRoles.SuperAdmin);

        (await superAdmin.PostAsync("/api/v1/ledger/check", null)).EnsureSuccessStatusCode();

        var page = await ReadRootsAsync();
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task A_broken_ledger_publishes_no_root()
    {
        await IssueAsync(2);
        await _api.TamperLedgerAsync(db => db.LedgerEntries.Where(e => e.Sequence == 1).ExecuteUpdateAsync(s => s.SetProperty(e => e.PayloadHash, new byte[32])));

        var check = await CheckLaterAsync();

        Assert.False(check.IsHealthy);
        Assert.Equal(0, await _api.QueryAsync(db => db.MerkleRoots.CountAsync()));
    }

    /// <summary>The application may add roots, so someone with its database login could add one for a day still to come.</summary>
    [Fact]
    public async Task A_root_for_a_day_still_to_come_is_not_shown()
    {
        await _api.QueryAsync(async db =>
        {
            db.MerkleRoots.Add(new DailyMerkleRoot
            {
                Day = BoardCalendar.Today(DateTimeOffset.UtcNow).AddDays(5),
                RootHash = new byte[32],
                FirstSequence = 1,
                LastSequence = 1,
                EntryCount = 1,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            return await db.SaveChangesAsync();
        });

        Assert.Equal(0, (await ReadRootsAsync()).GetProperty("totalCount").GetInt32());
    }

    private sealed class ShiftedClock(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + shift;
    }
}
