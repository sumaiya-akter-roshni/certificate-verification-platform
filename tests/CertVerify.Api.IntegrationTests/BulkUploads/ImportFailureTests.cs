using System.Net.Http.Headers;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.Auditing;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.UploadData;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>
/// A batch that keeps failing is tried again and, after three failures in a row, stops the import. Nothing of the
/// failed batches is kept, and the uploader can start the import again.
/// </summary>
public class ImportFailureTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_batch_that_fails_three_times_stops_the_import_which_the_uploader_can_start_again()
    {
        var refusals = new Refusals();
        await using var failing = api.WithWebHostBuilder(host =>
        {
            host.UseSetting("BulkUploads:ImportRetrySeconds", "0.05");
            host.ConfigureTestServices(services => refusals.RefuseBatchesOf(services));
        });
        var user = await api.CreateUserAsync(role: StaffRoles.Issuer);
        var issuer = api.CreateHttpsClient(failing);
        var (accessToken, _) = await issuer.SignInAsync(user);
        issuer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row(), Row()));

        var stopped = await issuer.ImportedAsync(upload.Id);

        Assert.Equal(("Failed", 0, 0), (stopped.Status, stopped.ImportedRows, stopped.SkippedRows));
        Assert.Equal(3, refusals.Count);
        await using (var db = TestSqlServer.CreateContext(api.Database.Owner))
        {
            Assert.Equal(0, await db.Certificates.CountAsync(c => c.BulkUploadId == upload.Id));
            Assert.Equal(3, await db.BulkUploadRows.CountAsync(r => r.BulkUploadId == upload.Id));
        }

        var client = api.CreateHttpsClient();
        client.DefaultRequestHeaders.Authorization = issuer.DefaultRequestHeaders.Authorization;
        var done = await client.ImportedAsync(upload.Id);

        Assert.Equal(("Completed", 3, 0), (done.Status, done.ImportedRows, done.SkippedRows));
        await using var check = TestSqlServer.CreateContext(api.Database.Owner);
        var entries = await check.AuditLogs.AsNoTracking().Where(a => a.EntityId == upload.Id.ToString()).OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
        Assert.Equal(new[] { "BulkUpload", "Import", "Import", "ImportCompleted" }, entries);
        Assert.Equal(3, await check.Certificates.CountAsync(c => c.BulkUploadId == upload.Id));
    }

    /// <summary>Makes the audit entries of every batch fail, as a database that refuses them would; single entries still work.</summary>
    private sealed class Refusals
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void RefuseBatchesOf(IServiceCollection services)
        {
            var real = services.Last(service => service.ServiceType == typeof(IAuditLog));
            services.Remove(real);
            services.AddScoped<IAuditLog>(provider =>
                new RefusingBatches((IAuditLog)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!), this));
        }

        public void Add() => Interlocked.Increment(ref _count);
    }

    private sealed class RefusingBatches(IAuditLog inner, Refusals refusals) : IAuditLog
    {
        public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default) => inner.WriteAsync(entry, cancellationToken);

        public Task WriteManyAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken = default)
        {
            refusals.Add();
            throw new InvalidOperationException("The audit log refuses the entries of a batch in this test.");
        }
    }
}
