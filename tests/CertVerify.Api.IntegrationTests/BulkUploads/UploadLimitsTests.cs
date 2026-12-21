using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CertVerify.Api.BulkUploads;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>
/// Checking a file takes memory, and the host has 256 MB: only a few files are checked at once, and each person may
/// upload a limited number of files an hour. Its own database, so the counts of other tests do not matter.
/// </summary>
public class UploadLimitsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly byte[] File = Encoding.UTF8.GetBytes(
        "ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,GPA,StudentName,FatherName,MotherName,DateOfBirth\n"
        + "SSC,2026,100001,123,2122334455,Science,4.83,Nusrat Jahan,Abdul Karim,Salma Begum,2010-05-14\n");

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client)
    {
        var body = new ByteArrayContent(File);
        body.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        return client.PostAsync("/api/v1/bulk-uploads?fileName=results.csv", body);
    }

    [Fact]
    public async Task While_two_files_are_being_checked_a_third_must_wait()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var gate = api.Services.GetRequiredService<UploadGate>();

        HttpResponseMessage busy;
        using (gate.TryStartCheck())
        using (gate.TryStartCheck())
        {
            Assert.Null(gate.TryStartCheck());
            busy = await UploadAsync(issuer);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, busy.StatusCode);
        Assert.Equal("files-being-checked", (await AuthClient.ProblemTypeAsync(busy))?.Split('/')[^1]);
        Assert.Equal(TimeSpan.FromMinutes(1), busy.Headers.RetryAfter?.Delta);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(issuer)).StatusCode);
    }

    [Fact]
    public async Task Each_person_may_upload_a_limited_number_of_files_an_hour()
    {
        using var limited = api.WithWebHostBuilder(web => web.UseSetting("RateLimits:UploadsPerHour", "2"));
        var (first, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (second, _) = await api.SignedInAsync(StaffRoles.Issuer);
        HttpClient On(HttpClient signedIn)
        {
            var client = api.CreateHttpsClient(limited);
            client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
            return client;
        }

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            answers.Add((await UploadAsync(On(first))).StatusCode);
        }

        var refused = await UploadAsync(On(first));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests], answers);
        Assert.Equal("too-many-uploads", (await AuthClient.ProblemTypeAsync(refused))?.Split('/')[^1]);
        Assert.NotNull(refused.Headers.RetryAfter?.Delta);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(On(second))).StatusCode);
    }
}
