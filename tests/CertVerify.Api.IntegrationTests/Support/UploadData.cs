using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>CSV files for a bulk upload, and the calls that upload, import and send them.</summary>
public static class UploadData
{
    public const string Uploads = "/api/v1/bulk-uploads";
    public const string Headings = "ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,GPA,StudentName,FatherName,MotherName,DateOfBirth";

    /// <summary>The EIIN of the first seeded institute.</summary>
    public const string SeededEiin = "100001";

    public sealed record Summary(
        Guid Id, string FileName, string Status, int TotalRows, int ValidRows, int InvalidRows, int ImportedRows, int SkippedRows,
        DateTimeOffset UploadedAt, DateTimeOffset? CompletedAt, Guid UploadedById, string? UploadedBy);

    /// <summary>A row for SSC 2026; the roll is new unless one is given.</summary>
    public static string Row(string? rollNo = null, string gpa = "4.83", string eiin = SeededEiin, string name = "Nusrat Jahan") =>
        $"SSC,2026,{eiin},{rollNo ?? DraftData.NextRoll()},2122334455,Science,{gpa},{name},Abdul Karim,Salma Begum,2010-05-14";

    public static byte[] Csv(params string[] rows) => Encoding.UTF8.GetBytes(string.Join("\r\n", [Headings, .. rows]) + "\r\n");

    public static async Task<Summary> UploadedAsync(this HttpClient client, byte[] content, string fileName = "students.csv")
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        var response = await client.PostAsync($"{Uploads}?fileName={Uri.EscapeDataString(fileName)}", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Summary>())!;
    }

    public static Task<HttpResponseMessage> ImportAsync(this HttpClient client, Guid id) => client.PostAsync($"{Uploads}/{id}/import", null);

    public static Task<HttpResponseMessage> SubmitUploadAsync(this HttpClient client, Guid id) => client.PostAsync($"{Uploads}/{id}/submit", null);

    public static async Task<Summary> SummaryAsync(this HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<Summary>($"{Uploads}/{id}"))!;

    /// <summary>Starts the import and waits until it has ended.</summary>
    public static async Task<Summary> ImportedAsync(this HttpClient client, Guid id)
    {
        var start = await client.ImportAsync(id);
        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        return await client.ImportEndedAsync(id);
    }

    /// <summary>Asks for the upload until its import has ended, for at most 30 seconds.</summary>
    public static async Task<Summary> ImportEndedAsync(this HttpClient client, Guid id)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var summary = await client.SummaryAsync(id);
            if (summary.Status != "Importing" || DateTime.UtcNow > until)
            {
                return summary;
            }

            await Task.Delay(100);
        }
    }
}
