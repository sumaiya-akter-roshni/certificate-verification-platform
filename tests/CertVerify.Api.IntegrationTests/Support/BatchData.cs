using System.Net;
using System.Net.Http.Json;
using static CertVerify.Api.IntegrationTests.Support.UploadData;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>Batches of certificates waiting for approval (US-14), and the calls that approve them.</summary>
public static class BatchData
{
    public sealed record Approval(
        Guid Id, Guid BulkUploadId, string Status, int TotalRows, int ApprovedRows, int SkippedRows,
        DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, Guid ApproverId, string? Approver);

    public sealed record Batch(Guid Id, string FileName, string? UploadedBy, DateTimeOffset UploadedAt, int PendingRows, int OwnRows, Approval? Approval);

    public sealed record BatchPage(IReadOnlyList<Batch> Items, int Page, int PageSize, int TotalCount);

    /// <summary>Uploads <paramref name="rows"/> rows, makes their drafts and sends them for approval.</summary>
    public static async Task<Guid> PendingBatchAsync(this HttpClient issuer, int rows = 3, string fileName = "students.csv")
    {
        var upload = await issuer.UploadedAsync(Csv(Enumerable.Range(0, rows).Select(_ => Row()).ToArray()), fileName);
        Assert.Equal("Completed", (await issuer.ImportedAsync(upload.Id)).Status);
        var sent = await issuer.SubmitUploadAsync(upload.Id);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        return upload.Id;
    }

    public static Task<HttpResponseMessage> ApproveBatchAsync(this HttpClient client, Guid id) => client.PostAsync($"{Uploads}/{id}/approve", null);

    public static async Task<Approval> ApprovalAsync(this HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<Approval>($"{Uploads}/{id}/approval"))!;

    public static async Task<BatchPage> BatchesAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<BatchPage>($"{Uploads}/batches?pageSize=100"))!;

    /// <summary>Starts approving the batch and waits until it has ended.</summary>
    public static async Task<Approval> ApprovedBatchAsync(this HttpClient client, Guid id)
    {
        var start = await client.ApproveBatchAsync(id);
        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        return await client.ApprovalEndedAsync(id);
    }

    /// <summary>Asks for the approval of the batch until it has ended, for at most 60 seconds.</summary>
    public static async Task<Approval> ApprovalEndedAsync(this HttpClient client, Guid id)
    {
        var until = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var approval = await client.ApprovalAsync(id);
            if (approval.Status != "Approving" || DateTime.UtcNow > until)
            {
                return approval;
            }

            await Task.Delay(100);
        }
    }
}
