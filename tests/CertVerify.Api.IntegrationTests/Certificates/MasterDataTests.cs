using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;

namespace CertVerify.Api.IntegrationTests.Certificates;

public class MasterDataTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Exams_list_shows_type_and_year()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Auditor);

        var exams = await client.GetFromJsonAsync<JsonElement>("/api/v1/exams");

        Assert.Contains(exams.EnumerateArray(), e => e.GetProperty("displayName").GetString() == "SSC 2025" && e.GetProperty("type").GetString() == "SSC");
    }

    [Fact]
    public async Task Institutions_can_be_searched_by_eiin_or_name()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var byEiin = await client.GetFromJsonAsync<JsonElement>("/api/v1/institutions?search=100002");
        var byName = await client.GetFromJsonAsync<JsonElement>("/api/v1/institutions?search=model%20college");

        Assert.Equal("Sample Model College", byEiin.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(1, byName.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("%25")]
    [InlineData("_")]
    [InlineData("[S]")]
    [InlineData("%5C")]
    public async Task Signs_with_a_meaning_in_sql_are_searched_as_they_are(string search)
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/v1/institutions?search={search}");

        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Page_size_is_capped_at_100()
    {
        var (client, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var page = await client.GetFromJsonAsync<JsonElement>("/api/v1/institutions?pageSize=5000");

        Assert.Equal(100, page.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Lists_need_login()
    {
        var response = await api.CreateHttpsClient().GetAsync("/api/v1/exams");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
