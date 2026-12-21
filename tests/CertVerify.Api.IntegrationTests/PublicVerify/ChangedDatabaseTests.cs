using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>Somebody with full rights on the database changes it. The next public check must notice, not the nightly one.</summary>
public class ChangedDatabaseTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<(Guid Id, string Token)> IssuedAsync(bool revoke = false)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        var number = await approver.ApproveAsync(id);
        if (revoke)
        {
            (await approver.RevokeAsync(id, number)).EnsureSuccessStatusCode();
        }
        return (id, await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync()));
    }

    private async Task<string> ResultAsync(string token)
    {
        using var client = api.CreateHttpsClient();
        return (await client.GetFromJsonAsync<JsonElement>($"/api/v1/public/verify/{token}")).GetProperty("result").GetString()!;
    }

    [Fact]
    public async Task A_revoked_certificate_set_back_to_Issued_is_Tampered()
    {
        var (id, token) = await IssuedAsync(revoke: true);
        Assert.Equal("Revoked", await ResultAsync(token));

        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Issued)));
        Assert.Equal("Tampered", await ResultAsync(token));

        await api.TamperAsync(db => db.Revocations.Where(r => r.CertificateId == id).ExecuteDeleteAsync());
        Assert.Equal("Tampered", await ResultAsync(token));
    }

    [Fact]
    public async Task A_certificate_revoked_in_the_database_only_is_Tampered()
    {
        var (id, token) = await IssuedAsync();

        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Revoked)));

        Assert.Equal("Tampered", await ResultAsync(token));
    }

    [Fact]
    public async Task A_changed_revocation_date_is_Tampered()
    {
        var (id, token) = await IssuedAsync(revoke: true);

        await api.TamperAsync(db => db.Revocations.Where(r => r.CertificateId == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, DateTimeOffset.UtcNow.AddYears(-1))));

        Assert.Equal("Tampered", await ResultAsync(token));
    }

    [Fact]
    public async Task A_changed_or_missing_ledger_entry_is_Tampered()
    {
        var (changed, changedToken) = await IssuedAsync();
        var (missing, missingToken) = await IssuedAsync();
        var (_, untouchedToken) = await IssuedAsync();

        await api.TamperLedgerAsync(async db =>
        {
            await db.LedgerEntries.Where(e => e.CertificateId == changed).ExecuteUpdateAsync(s => s.SetProperty(e => e.CreatedAt, DateTimeOffset.UtcNow.AddYears(-1)));
            await db.LedgerEntries.Where(e => e.CertificateId == missing).ExecuteDeleteAsync();
        });

        Assert.Equal("Tampered", await ResultAsync(changedToken));
        Assert.Equal("Tampered", await ResultAsync(missingToken));
        Assert.Equal("Authentic", await ResultAsync(untouchedToken));
    }

    [Fact]
    public async Task No_QR_is_made_for_a_certificate_that_differs_from_the_ledger()
    {
        var (id, _) = await IssuedAsync(revoke: true);
        await api.TamperAsync(db => db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Issued)));
        await using var scope = api.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<GetCertificateDocumentHandler>().HandleAsync(id, DocumentFile.Qr);

        Assert.Equal(DocumentStatus.RecordMismatch, result.Status);
    }

    [Fact]
    public async Task Checks_while_the_certificate_is_being_revoked_never_say_Tampered()
    {
        for (var round = 0; round < 5; round++)
        {
            var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
            var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
            var id = await issuer.CreatePendingAsync();
            var number = await approver.ApproveAsync(id);
            var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());

            var checks = Enumerable.Range(0, 20).Select(_ => ResultAsync(token)).ToList();
            (await approver.RevokeAsync(id, number)).EnsureSuccessStatusCode();
            checks.AddRange(Enumerable.Range(0, 10).Select(_ => ResultAsync(token)));

            Assert.DoesNotContain("Tampered", await Task.WhenAll(checks));
            Assert.Equal("Revoked", await ResultAsync(token));
        }
    }
}
