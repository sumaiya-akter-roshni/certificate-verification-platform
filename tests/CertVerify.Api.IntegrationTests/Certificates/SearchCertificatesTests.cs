using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>US-08: staff find a certificate by number, name, roll or registration, and filter the list.</summary>
public class SearchCertificatesTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static async Task<List<Guid>> FindAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/v1/certificates?pageSize=100&{query}"))
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();

    [Fact]
    public async Task Search_finds_a_name_a_roll_a_registration_or_a_number()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var (approver, _) = await api.SignedInAsync(StaffRoles.Approver);
        var roll = NextRoll();
        var id = await issuer.CreatePendingAsync(Draft(rollNo: roll, studentName: "Findable Person"));
        await issuer.CreateDraftAsync(Draft(studentName: "Somebody Else"));
        var number = await approver.ApproveAsync(id);

        Assert.Equal([id], await FindAsync(issuer, "search=findable"));
        Assert.Equal([id], await FindAsync(issuer, "search=%20able%20person%20"));
        Assert.Equal([id], await FindAsync(issuer, $"search={roll}"));
        Assert.Equal([id], await FindAsync(issuer, $"search={number}"));
        Assert.Equal([id], await FindAsync(issuer, $"search={number[^7..]}"));
        Assert.Contains(id, await FindAsync(issuer, "search=21223344"));
        Assert.Empty(await FindAsync(issuer, "search=No%20such%20student"));
        Assert.Empty(await FindAsync(issuer, "search=Father"));
    }

    [Fact]
    public async Task Filters_work_alone_and_together()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var hsc = SeedData.Exams.First(e => e.Type == ExamType.Hsc);
        var (inHsc, _) = await issuer.CreateDraftAsync(Draft(examId: hsc.Id, studentName: "Filter One"));
        var (inSsc, _) = await issuer.CreateDraftAsync(Draft(studentName: "Filter Two"));
        var pending = await issuer.CreatePendingAsync(Draft(studentName: "Filter Three"));

        Assert.Equal([inHsc], await FindAsync(issuer, $"search=Filter&examId={hsc.Id}"));
        Assert.Equal([pending, inSsc], await FindAsync(issuer, $"search=Filter&year=2025&examId={Ssc2025}"));
        Assert.Equal([pending], await FindAsync(issuer, "search=Filter&status=PendingApproval"));
        Assert.Equal(3, (await FindAsync(issuer, $"search=Filter&institutionId={Institution}")).Count);
        Assert.Empty(await FindAsync(issuer, $"search=Filter&institutionId={SeedData.Institutions[1].Id}"));
        Assert.Empty(await FindAsync(issuer, "search=Filter&year=1999"));
    }

    [Theory]
    [InlineData("%25")]
    [InlineData("_")]
    [InlineData("[A-Z]")]
    public async Task Signs_with_a_meaning_in_sql_are_searched_as_they_are(string search)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        await issuer.CreateDraftAsync();

        Assert.Empty(await FindAsync(issuer, $"search={search}"));
    }

    [Fact]
    public async Task A_search_that_is_too_long_is_refused()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await issuer.GetAsync($"/api/v1/certificates?search={new string('a', 151)}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("search", out _));
    }
}
