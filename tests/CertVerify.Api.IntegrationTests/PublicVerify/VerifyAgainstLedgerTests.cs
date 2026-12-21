using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.PublicVerify;

/// <summary>Every public check compares the certificate with its ledger entries (SRS section 5.2, rule 2), not only the nightly check.</summary>
public class VerifyAgainstLedgerTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record Issued(Guid Id, string Token, string Number, string QrText, Guid ApproverId);

    [Fact]
    public async Task A_revoked_certificate_set_back_to_Issued_is_Tampered_in_every_check()
    {
        var issued = await IssueAsync();
        await api.RevokeAsync(issued.Id, issued.ApproverId);
        await AssertEveryCheckSaysAsync("Revoked", issued);

        await api.TamperAsync(db => HideRevocationAsync(db, issued.Id));

        await AssertEveryCheckSaysAsync("Tampered", issued);
    }

    [Fact]
    public async Task Calling_the_revoke_entry_an_issue_entry_does_not_hide_it()
    {
        var issued = await IssueAsync();
        await api.RevokeAsync(issued.Id, issued.ApproverId);

        await api.TamperAsync(async db =>
        {
            await HideRevocationAsync(db, issued.Id);
            await db.LedgerEntries.Where(e => e.CertificateId == issued.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.EventType, LedgerEventType.Issued));
        });

        await AssertEveryCheckSaysAsync("Tampered", issued);
    }

    [Fact]
    public async Task A_certificate_without_a_ledger_entry_is_Tampered()
    {
        var issued = await IssueAsync();

        await api.TamperAsync(db => db.LedgerEntries.Where(e => e.CertificateId == issued.Id).ExecuteDeleteAsync());

        await AssertEveryCheckSaysAsync("Tampered", issued);
    }

    [Fact]
    public async Task A_certificate_that_differs_from_its_ledger_entry_is_Tampered()
    {
        var issued = await IssueAsync();

        await api.TamperAsync(db => db.LedgerEntries.Where(e => e.CertificateId == issued.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.PayloadHash, new byte[LedgerChain.HashLength])));

        await AssertEveryCheckSaysAsync("Tampered", issued);
    }

    [Fact]
    public async Task A_status_Revoked_without_a_ledger_entry_is_Tampered()
    {
        var issued = await IssueAsync();

        await api.QueryAsync(db => db.Certificates.Where(c => c.Id == issued.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Revoked)));

        await AssertEveryCheckSaysAsync("Tampered", issued);
    }

    private static async Task HideRevocationAsync(CertVerifyDbContext db, Guid id)
    {
        await db.Revocations.Where(r => r.CertificateId == id).ExecuteDeleteAsync();
        await db.Certificates.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CertificateStatus.Issued));
    }

    private async Task<Issued> IssueAsync()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        (await approver.PostAsync($"/api/v1/certificates/{id}/approve", null)).EnsureSuccessStatusCode();
        await using var scope = api.Services.CreateAsyncScope();
        var document = (await scope.ServiceProvider.GetRequiredService<GetCertificateDocumentHandler>().HandleAsync(id)).Document!;
        var token = await api.QueryAsync(db => db.Certificates.Where(c => c.Id == id).Select(c => c.VerificationToken!).SingleAsync());
        return new Issued(id, token, document.CertificateNo, document.QrContent, approverUser.Id);
    }

    /// <summary>By QR link, by certificate number and by the text inside the QR.</summary>
    private async Task AssertEveryCheckSaysAsync(string expected, Issued issued)
    {
        using var anonymous = api.CreateHttpsClient();
        Assert.Equal(expected, await ResultAsync(await anonymous.GetAsync($"/api/v1/public/verify/{issued.Token}")));
        Assert.Equal(expected, await ResultAsync(await anonymous.GetAsync($"/api/v1/public/verify?certificateNo={issued.Number}")));
        Assert.Equal(expected, await ResultAsync(await anonymous.PostAsJsonAsync("/api/v1/public/verify/qr", new { payload = issued.QrText })));
    }

    private static async Task<string?> ResultAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result").GetString();
    }
}
