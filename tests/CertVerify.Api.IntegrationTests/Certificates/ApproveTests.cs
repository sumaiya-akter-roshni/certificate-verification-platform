using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using CertVerify.Application.Signing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using CertVerify.Verification;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-06: approve a pending certificate (number, signature, token, ledger entry in one transaction).</summary>
public partial class ApproveTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [GeneratedRegex(@"^DEB-\d{4}-\d{7}$")]
    private static partial Regex NumberFormat();

    private static async Task<HttpResponseMessage> ApproveAsync(HttpClient client, Guid id) =>
        await client.PostAsync($"/api/v1/certificates/{id}/approve", null);

    private static int NumberPart(string certificateNo) => int.Parse(certificateNo[^7..], System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Approval_issues_a_signed_certificate_with_a_ledger_entry()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, approverUser) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();

        var response = await ApproveAsync(approver, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var number = body.GetProperty("certificateNo").GetString()!;
        Assert.Matches(NumberFormat(), number);
        Assert.Equal("Issued", body.GetProperty("status").GetString());
        Assert.Equal(ApiFactory.CertificateKid, body.GetProperty("keyId").GetString());

        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id));
        Assert.Equal(CertificateStatus.Issued, saved.Status);
        Assert.Equal(number, saved.CertificateNo);
        Assert.Equal(approverUser.Id, saved.ApprovedById);
        Assert.NotNull(saved.IssuedAt);
        Assert.Equal(12, saved.VerificationToken!.Length);
        Assert.Equal(16, saved.PrivateSalt!.Length);
        Assert.Equal(64, saved.Signature!.Length);

        var ledger = await api.QueryAsync(db => db.LedgerEntries.SingleAsync(e => e.CertificateId == id));
        Assert.Equal(body.GetProperty("ledgerSequence").GetInt64(), ledger.Sequence);
        Assert.Equal(LedgerEventType.Issued, ledger.EventType);
        Assert.Equal(saved.CanonicalHash, ledger.PayloadHash);
        Assert.Equal(LedgerChain.EntryHash(ledger), ledger.EntryHash);

        var audit = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action == AuditActions.Approve));
        Assert.Equal(approverUser.Id, audit.UserId);
    }

    [Fact]
    public async Task The_signature_checks_with_the_Board_public_key_after_rebuilding_from_the_database()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync(Draft(studentName: "Student Signed"));
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(approver, id)).StatusCode);

        var c = await api.QueryAsync(db => db.Certificates.SingleAsync(x => x.Id == id));
        var exam = await api.QueryAsync(db => db.Exams.SingleAsync(e => e.Id == c.ExamId));
        var eiin = await api.QueryAsync(db => db.Institutions.Where(i => i.Id == c.InstitutionId).Select(i => i.Eiin).SingleAsync());
        var kid = await api.QueryAsync(db => db.SigningKeys.Where(k => k.Id == c.SigningKeyId).Select(k => k.Kid).SingleAsync());
        var issueDate = DateOnly.FromDateTime(c.IssuedAt!.Value.ToOffset(TimeSpan.FromHours(6)).DateTime);

        var payload = new CertificatePayload(
            c.CertificateNo!, c.StudentName, exam.Type.ToString().ToUpperInvariant(), exam.Year, c.StudentGroup.ToString(), eiin,
            CertificatePayload.FormatGpa(c.Gpa), CertificatePayload.FormatDate(issueDate),
            PrivateDigest.Compute(c.FatherName, c.MotherName, c.DateOfBirth, c.RegistrationNo, c.PrivateSalt));
        var canonical = payload.ToCanonicalJson();
        var jws = CertificateJws.Compact(CertificateJws.SigningInput(kid, canonical), c.Signature);

        Assert.Equal(c.CanonicalHash, SHA256.HashData(canonical));
        var check = CertificateJws.Verify(jws, k => k == ApiFactory.CertificateKid ? ApiFactory.CertificateKey : null);
        Assert.Equal(SignatureCheck.Valid, check.Result);
        Assert.Equal("Student Signed", check.Payload!.StudentName);
    }

    [Fact]
    public async Task Numbers_follow_each_other_and_the_ledger_links_the_entries()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var first = await issuer.CreatePendingAsync();
        var second = await issuer.CreatePendingAsync();

        var a = await (await ApproveAsync(approver, first)).Content.ReadFromJsonAsync<JsonElement>();
        var b = await (await ApproveAsync(approver, second)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(NumberPart(a.GetProperty("certificateNo").GetString()!) + 1, NumberPart(b.GetProperty("certificateNo").GetString()!));
        Assert.Equal(a.GetProperty("ledgerSequence").GetInt64() + 1, b.GetProperty("ledgerSequence").GetInt64());
        var entries = await api.QueryAsync(db => db.LedgerEntries.Where(e => e.CertificateId == first || e.CertificateId == second).OrderBy(e => e.Sequence).ToListAsync());
        Assert.Equal(entries[0].EntryHash, entries[1].PreviousHash);
    }

    [Fact]
    public async Task The_creator_cannot_approve_their_own_certificate()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var id = await admin.CreatePendingAsync();

        var response = await ApproveAsync(admin, id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("https://verify.example/errors/maker-checker", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString());
        Assert.Equal(CertificateStatus.PendingApproval, (await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == id))).Status);
    }

    [Fact]
    public async Task A_draft_or_an_issued_certificate_cannot_be_approved()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var (draft, _) = await issuer.CreateDraftAsync();
        var pending = await issuer.CreatePendingAsync();
        await ApproveAsync(approver, pending);

        var draftAnswer = await ApproveAsync(approver, draft);
        var againAnswer = await ApproveAsync(approver, pending);

        Assert.Equal(HttpStatusCode.Conflict, draftAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, againAnswer.StatusCode);
        Assert.Equal("Certificate is Issued, not PendingApproval.", (await againAnswer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(1, await api.QueryAsync(db => db.LedgerEntries.CountAsync(e => e.CertificateId == pending)));
    }

    [Fact]
    public async Task An_issuer_cannot_approve()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (otherIssuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var id = await issuer.CreatePendingAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync(otherIssuer, id)).StatusCode);
    }

    [Fact]
    public async Task Two_approvers_at_once_issue_it_only_once()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (one, _) = await api.SignedInAsync(StaffRoles.Approver);
        var (two, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();

        var answers = await Task.WhenAll(ApproveAsync(one, id), ApproveAsync(two, id));

        Assert.Single(answers, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(answers, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await api.QueryAsync(db => db.LedgerEntries.CountAsync(e => e.CertificateId == id)));
    }

    [Fact]
    public async Task Forty_approvals_at_once_give_forty_numbers_in_a_row_and_an_unbroken_ledger()
    {
        const int count = 40;
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var ids = await Task.WhenAll(Enumerable.Range(0, count).Select(_ => issuer.CreatePendingAsync()));

        var answers = await Task.WhenAll(ids.Select(id => ApproveAsync(approver, id)));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        var numbers = await api.QueryAsync(db => db.Certificates.Where(c => ids.Contains(c.Id)).Select(c => c.CertificateNo!).ToListAsync());
        var serials = numbers.Select(n => int.Parse(n[^7..], System.Globalization.CultureInfo.InvariantCulture)).Order().ToList();
        Assert.Equal(Enumerable.Range(serials[0], count), serials);
        var (superAdmin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var check = await (await superAdmin.PostAsync("/api/v1/ledger/check", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", check.GetProperty("status").GetString());
    }

    [Fact]
    public async Task If_signing_fails_nothing_is_saved_and_no_number_is_used_up()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        // Same database and token key, but a signer that fails. The approver's token works on both.
        using var failing = api.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<ISigningService, BrokenSigner>()));
        using var failingClient = api.CreateHttpsClient(failing);
        failingClient.DefaultRequestHeaders.Authorization = approver.DefaultRequestHeaders.Authorization;
        var before = await issuer.CreatePendingAsync();
        var victim = await issuer.CreatePendingAsync();
        var after = await issuer.CreatePendingAsync();
        var firstNumber = (await (await ApproveAsync(approver, before)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("certificateNo").GetString()!;
        var ledgerCount = await api.QueryAsync(db => db.LedgerEntries.CountAsync());

        var response = await ApproveAsync(failingClient, victim);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var saved = await api.QueryAsync(db => db.Certificates.SingleAsync(c => c.Id == victim));
        Assert.Equal(CertificateStatus.PendingApproval, saved.Status);
        Assert.Null(saved.CertificateNo);
        Assert.Null(saved.Signature);
        Assert.Equal(ledgerCount, await api.QueryAsync(db => db.LedgerEntries.CountAsync()));
        Assert.False(await api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.EntityId == victim.ToString() && a.Action == AuditActions.Approve)));

        var next = (await (await ApproveAsync(approver, after)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("certificateNo").GetString()!;
        Assert.Equal(NumberPart(firstNumber) + 1, NumberPart(next));
    }

    /// <summary>Gets the active key, then fails to sign, like Key Vault not answering. Runs after the number is taken.</summary>
    private sealed class BrokenSigner : ISigningService
    {
        public Task<ActiveSigningKey> GetActiveKeyAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new ActiveSigningKey(Guid.Empty, ApiFactory.CertificateKid));

        public Task<byte[]> SignDigestAsync(ActiveSigningKey key, byte[] digest, CancellationToken cancellationToken = default) =>
            throw new SigningUnavailableException("Key Vault did not answer.");
    }

    [Fact]
    public async Task A_ledger_that_stays_busy_is_a_plain_try_again_and_saves_nothing()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var id = await issuer.CreatePendingAsync();
        await using var other = TestSqlServer.CreateContext(api.Database.Owner);
        await using var transaction = await other.Database.BeginTransactionAsync();
        await other.Database.ExecuteSqlRawAsync("EXEC sp_getapplock @Resource = N'CertVerify.Ledger', @LockMode = 'Exclusive', @LockOwner = 'Transaction'");

        var busy = await approver.PostAsync($"/api/v1/certificates/{id}/approve", null);
        await transaction.RollbackAsync();
        var free = await approver.PostAsync($"/api/v1/certificates/{id}/approve", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
        Assert.Equal("https://verify.example/errors/ledger-busy", (await busy.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString());
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
    }
}
