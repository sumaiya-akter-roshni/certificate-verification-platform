using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Signing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.BatchData;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>
/// A batch is approved one certificate a transaction. A server that stops in between finishes the batch when it starts
/// again, a certificate that somebody changed meanwhile is left as it is, and a certificate that cannot be signed stops
/// the batch, which the Approver can start again.
/// </summary>
public class BatchApprovalRestartTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_batch_stopped_half_way_is_finished_after_a_restart_without_a_certificate_twice()
    {
        await using var stopped = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ApproveInBackground", "false"));
        var (issuer, approver, approverId) = await ClientsAsync(stopped);
        var id = await issuer.PendingBatchAsync(3);
        Assert.Equal(HttpStatusCode.Accepted, (await approver.ApproveBatchAsync(id)).StatusCode);

        await using (var scope = stopped.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<BatchApprovalStepHandler>().HandleAsync(id));
        }

        var halfway = await approver.ApprovalAsync(id);
        Assert.Equal(("Approving", 3, 1), (halfway.Status, halfway.TotalRows, halfway.ApprovedRows));

        // A new server looks for unfinished batches when it starts.
        await using var restarted = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ApproveInBackground", "true"));
        var client = api.CreateHttpsClient(restarted);
        client.DefaultRequestHeaders.Authorization = approver.DefaultRequestHeaders.Authorization;
        var done = await client.ApprovalEndedAsync(id);

        Assert.Equal(("Completed", 3), (done.Status, done.ApprovedRows));
        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        var ids = await db.Certificates.Where(c => c.BulkUploadId == id).Select(c => c.Id).ToListAsync();
        Assert.Equal(3, await db.LedgerEntries.CountAsync(e => ids.Contains(e.CertificateId)));
        Assert.Equal(3, await db.AuditLogs.CountAsync(a => a.Action == "Approve" && a.UserId == approverId));
    }

    [Fact]
    public async Task A_batch_cannot_be_started_twice_and_a_certificate_changed_meanwhile_is_left_as_it_is()
    {
        await using var stopped = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ApproveInBackground", "false"));
        var (issuer, approver, _) = await ClientsAsync(stopped);
        var (_, other, _) = await ClientsAsync(stopped); // a second Approver
        var id = await issuer.PendingBatchAsync(3);
        Assert.Equal(HttpStatusCode.Accepted, (await approver.ApproveBatchAsync(id)).StatusCode);

        var twice = await other.ApproveBatchAsync(id);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("This batch is being approved already.", (await twice.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        var rejected = await api.QueryAsync(db => db.Certificates.Where(c => c.BulkUploadId == id).OrderBy(c => c.RollNo).Select(c => c.Id).LastAsync());
        Assert.Equal(HttpStatusCode.OK, (await other.PostAsJsonAsync($"/api/v1/certificates/{rejected}/reject", new { reason = "The GPA does not match the sheet." })).StatusCode);

        await using (var scope = stopped.Services.CreateAsyncScope())
        {
            var steps = scope.ServiceProvider.GetRequiredService<BatchApprovalStepHandler>();
            var more = 0;
            while (await steps.HandleAsync(id))
            {
                Assert.True(++more <= 3, "The batch never ended.");
            }
        }

        var done = await approver.ApprovalAsync(id);
        Assert.Equal(("Completed", 3, 2), (done.Status, done.TotalRows, done.ApprovedRows));
        var left = await api.QueryAsync(db => db.Certificates.AsNoTracking().SingleAsync(c => c.Id == rejected));
        Assert.Equal((CertificateStatus.Draft, "The GPA does not match the sheet."), (left.Status, left.RejectionReason));
    }

    [Fact]
    public async Task A_step_of_a_batch_that_is_not_being_approved_does_nothing()
    {
        await using var stopped = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ApproveInBackground", "false"));
        var (issuer, _, _) = await ClientsAsync(stopped);
        var id = await issuer.PendingBatchAsync(1);

        await using var scope = stopped.Services.CreateAsyncScope();
        var steps = scope.ServiceProvider.GetRequiredService<BatchApprovalStepHandler>();

        Assert.False(await steps.HandleAsync(id));
        Assert.False(await steps.HandleAsync(Guid.NewGuid()));
        Assert.Equal(1, await api.QueryAsync(db => db.Certificates.CountAsync(c => c.BulkUploadId == id && c.Status == CertificateStatus.PendingApproval)));
    }

    [Fact]
    public async Task A_certificate_that_cannot_be_signed_three_times_stops_the_batch_which_can_be_started_again()
    {
        var refusals = new Refusals();
        await using var failing = api.WithWebHostBuilder(host =>
        {
            host.UseSetting("BulkUploads:ApprovalRetrySeconds", "0.05");
            host.ConfigureTestServices(services => refusals.RefuseSigningIn(services));
        });
        var (issuer, approver, _) = await ClientsAsync(failing);
        var id = await issuer.PendingBatchAsync(2);

        var stopped = await approver.ApprovedBatchAsync(id);

        Assert.Equal(("Failed", 2, 0), (stopped.Status, stopped.TotalRows, stopped.ApprovedRows));
        Assert.Equal(3, refusals.Count);
        Assert.Equal(2, await api.QueryAsync(db => db.Certificates.CountAsync(c => c.BulkUploadId == id && c.Status == CertificateStatus.PendingApproval)));

        var healthy = api.CreateHttpsClient();
        healthy.DefaultRequestHeaders.Authorization = approver.DefaultRequestHeaders.Authorization;
        var done = await healthy.ApprovedBatchAsync(id);

        Assert.Equal(("Completed", 2, 2), (done.Status, done.TotalRows, done.ApprovedRows));
        var actions = await api.QueryAsync(db => db.AuditLogs.AsNoTracking().Where(a => a.EntityId == id.ToString()).OrderBy(a => a.Id).Select(a => a.Action).ToListAsync());
        Assert.Equal(new[] { "ApproveBatch", "ApproveBatch", "ApproveBatchCompleted" }, actions.Skip(3));
    }

    /// <summary>An Issuer and an Approver signed in on <paramref name="factory"/>.</summary>
    private async Task<(HttpClient Issuer, HttpClient Approver, Guid ApproverId)> ClientsAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        var issuerUser = await api.CreateUserAsync(role: StaffRoles.Issuer);
        var approverUser = await api.CreateUserAsync(role: StaffRoles.Approver);
        var issuer = api.CreateHttpsClient(factory);
        var approver = api.CreateHttpsClient(factory);
        issuer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await issuer.SignInAsync(issuerUser)).AccessToken);
        approver.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await approver.SignInAsync(approverUser)).AccessToken);
        return (issuer, approver, approverUser.Id);
    }

    /// <summary>Makes every signature fail, as a signing service that is down would.</summary>
    private sealed class Refusals
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void RefuseSigningIn(IServiceCollection services)
        {
            var real = services.Last(service => service.ServiceType == typeof(ISigningService));
            services.Remove(real);
            services.AddScoped<ISigningService>(provider => new RefusingSigner(
                real.ImplementationFactory is { } make ? (ISigningService)make(provider) : (ISigningService)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!),
                this));
        }

        public void Add() => Interlocked.Increment(ref _count);
    }

    private sealed class RefusingSigner(ISigningService inner, Refusals refusals) : ISigningService
    {
        public Task<ActiveSigningKey> GetActiveKeyAsync(CancellationToken cancellationToken = default) => inner.GetActiveKeyAsync(cancellationToken);

        public Task<byte[]> SignDigestAsync(ActiveSigningKey key, byte[] digest, CancellationToken cancellationToken = default)
        {
            refusals.Add();
            throw new SigningUnavailableException("The signing service is down in this test.");
        }
    }
}
