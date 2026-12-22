using System.Net;
using System.Net.Http.Headers;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Application.BulkUploads;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CertVerify.Api.IntegrationTests.Support.UploadData;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>
/// The import runs in batches, each saved in one transaction. A server that stops between two batches finishes the
/// import when it starts again, without making a draft twice or leaving a row out.
/// </summary>
public class ImportRestartTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task An_import_stopped_between_batches_is_finished_after_a_restart_without_a_row_twice()
    {
        await using var stopped = api.WithWebHostBuilder(host =>
        {
            host.UseSetting("BulkUploads:ImportInBackground", "false");
            host.UseSetting("BulkUploads:ImportBatchSize", "2");
        });
        var user = await api.CreateUserAsync(role: StaffRoles.Issuer);
        var issuer = api.CreateHttpsClient(stopped);
        var (accessToken, _) = await issuer.SignInAsync(user);
        issuer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var upload = await issuer.UploadedAsync(Csv(Row(), Row(), Row(), Row(), Row()));
        Assert.Equal(HttpStatusCode.Accepted, (await issuer.ImportAsync(upload.Id)).StatusCode);

        await using (var scope = stopped.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<ImportBatchHandler>().HandleAsync(upload.Id));
        }

        var halfway = await issuer.SummaryAsync(upload.Id);
        Assert.Equal(("Importing", 2, 0), (halfway.Status, halfway.ImportedRows, halfway.SkippedRows));

        await using var restarted = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ImportBatchSize", "2"));
        var client = api.CreateHttpsClient(restarted);
        client.DefaultRequestHeaders.Authorization = issuer.DefaultRequestHeaders.Authorization;
        var done = await client.ImportEndedAsync(upload.Id);

        Assert.Equal(("Completed", 5, 0), (done.Status, done.ImportedRows, done.SkippedRows));
        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        var rolls = await db.Certificates.Where(c => c.BulkUploadId == upload.Id).Select(c => c.RollNo).ToListAsync();
        Assert.Equal(5, rolls.Distinct().Count());
        Assert.Equal(5, rolls.Count);
        Assert.Equal(0, await db.BulkUploadRows.CountAsync(r => r.BulkUploadId == upload.Id));
        Assert.Equal(5, await db.AuditLogs.CountAsync(a => a.Action == "Create" && a.UserId == user.Id));
    }

    [Fact]
    public async Task A_batch_of_an_upload_that_is_not_being_imported_does_nothing()
    {
        await using var stopped = api.WithWebHostBuilder(host => host.UseSetting("BulkUploads:ImportInBackground", "false"));
        var user = await api.CreateUserAsync(role: StaffRoles.Issuer);
        var issuer = api.CreateHttpsClient(stopped);
        var (accessToken, _) = await issuer.SignInAsync(user);
        issuer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var upload = await issuer.UploadedAsync(Csv(Row()));

        await using var scope = stopped.Services.CreateAsyncScope();
        var batches = scope.ServiceProvider.GetRequiredService<ImportBatchHandler>();

        Assert.False(await batches.HandleAsync(upload.Id));
        Assert.False(await batches.HandleAsync(Guid.NewGuid()));
        Assert.Equal(("Previewed", 0), ((await issuer.SummaryAsync(upload.Id)).Status, (await issuer.SummaryAsync(upload.Id)).ImportedRows));
    }
}
