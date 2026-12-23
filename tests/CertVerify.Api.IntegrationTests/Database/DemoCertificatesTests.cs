using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.Documentation;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Api.Setup;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Database;

/// <summary>
/// "setup-database" with Seed:DemoCertificates: made-up certificates for a test site, made the way staff make them
/// (the demo Issuer drafts and submits, the demo Approver signs or revokes), so every check on them is the real one.
/// </summary>
public class DemoCertificatesTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Adds_issued_revoked_pending_and_draft_certificates_once()
    {
        using var anyone = api.CreateHttpsClient(); // starts the API, which registers its signing key

        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoCertificates.AddAsync(api.Services));
        Assert.Contains("Seed:DemoPassword", missing.Message);

        var issuer = await CreateDemoStaffAsync(StaffSeeder.DemoIssuer, StaffRoles.Issuer);
        var approver = await CreateDemoStaffAsync(StaffSeeder.DemoApprover, StaffRoles.Approver);

        var added = await DemoCertificates.AddAsync(api.Services);

        Assert.Equal(12, added.Count);
        Assert.Equal(
            [(CertificateStatus.Issued, 9), (CertificateStatus.Revoked, 1), (CertificateStatus.PendingApproval, 1), (CertificateStatus.Draft, 1)],
            added.GroupBy(c => c.Status).Select(g => (g.Key, g.Count())));
        Assert.All(added.Where(c => c.Status is CertificateStatus.Issued or CertificateStatus.Revoked), c => Assert.NotNull(c.CertificateNo));

        foreach (var certificate in added.Where(c => c.Status == CertificateStatus.Issued))
        {
            Assert.Equal("Authentic", await anyone.VerifyAsync(api, certificate.Id));
        }

        Assert.Equal("Revoked", await anyone.VerifyAsync(api, added.Single(c => c.Status == CertificateStatus.Revoked).Id));

        // The Swagger page asks its reader to try this one first.
        var example = await anyone.PostAsJsonAsync("/api/v1/public/verify/search", Examples.ByExam);
        Assert.Equal("Authentic", (await example.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("result").GetString());

        var made = await api.QueryAsync(db => db.Certificates.Select(c => new { c.CreatedById, c.ApprovedById }).ToListAsync());
        Assert.All(made, c => Assert.Equal(issuer, c.CreatedById));
        Assert.Equal(10, made.Count(c => c.ApprovedById == approver));
        Assert.True(await api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.UserId == approver)));

        Assert.Empty(await DemoCertificates.AddAsync(api.Services));
        Assert.Equal(12, await api.QueryAsync(db => db.Certificates.CountAsync()));
    }

    private async Task<Guid> CreateDemoStaffAsync(string email, string role)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = "Demo", CreatedAt = DateTimeOffset.UtcNow };
        Assert.True((await users.CreateAsync(user, ApiFactory.Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }
}
