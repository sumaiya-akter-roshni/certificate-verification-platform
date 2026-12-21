using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using static CertVerify.Api.IntegrationTests.Support.DraftData;

namespace CertVerify.Api.IntegrationTests.Certificates;

/// <summary>A new exam year or institute is added on a page, not with SQL (R-13).</summary>
public class ManageMasterDataTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Exams = "/api/v1/exams";
    private const string Institutions = "/api/v1/institutions";

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<HttpClient> AdminAsync() => (await api.SignedInAsync(StaffRoles.SuperAdmin)).Client;

    [Fact]
    public async Task A_new_exam_can_be_used_for_a_draft()
    {
        var admin = await AdminAsync();

        var created = await admin.PostAsJsonAsync(Exams, new { type = "hsc", year = 1995 });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var exam = await JsonAsync(created);
        Assert.Equal("HSC 1995", exam.GetProperty("displayName").GetString());
        await admin.CreateDraftAsync(Draft(examId: exam.GetProperty("id").GetGuid()));
        var again = await admin.PostAsJsonAsync(Exams, new { type = "HSC", year = 1995 });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.EndsWith("/already-exists", await AuthClient.ProblemTypeAsync(again));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("JSC", 1899)]
    [InlineData("1", 2200)]
    public async Task An_exam_needs_a_known_type_and_a_real_year(string? type, int? year)
    {
        var response = await (await AdminAsync()).PostAsJsonAsync(Exams, new { type, year });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(["type", "year"], (await JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task An_institute_is_added_switched_off_and_on()
    {
        var admin = await AdminAsync();

        var created = await admin.PostAsJsonAsync(Institutions, new { eiin = " 123456 ", name = " New Town College ", district = "Dhaka" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await JsonAsync(created)).GetProperty("id").GetGuid();
        Assert.Equal(1, await CountAsync(admin, "search=123456"));

        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"{Institutions}/{id}", new { isActive = false })).StatusCode);
        Assert.Equal(0, await CountAsync(admin, "search=123456"));
        Assert.Equal(1, await CountAsync(admin, "search=123456&includeInactive=true"));

        (await admin.PatchAsJsonAsync($"{Institutions}/{id}", new { isActive = true })).EnsureSuccessStatusCode();
        Assert.Equal(1, await CountAsync(admin, "search=New%20Town"));

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Institutions, new { eiin = "123456", name = "Other", district = "Dhaka" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PatchAsJsonAsync($"{Institutions}/{Guid.NewGuid()}", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PatchAsJsonAsync($"{Institutions}/{id}", new { })).StatusCode);
    }

    [Fact]
    public async Task An_institute_needs_a_code_a_name_and_a_district()
    {
        var response = await (await AdminAsync()).PostAsJsonAsync(Institutions, new { eiin = "12a456" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(["district", "eiin", "name"], (await JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task Other_roles_only_read()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        Assert.Equal(HttpStatusCode.Forbidden, (await issuer.PostAsJsonAsync(Exams, new { type = "SSC", year = 1996 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await issuer.PostAsJsonAsync(Institutions, new { eiin = "123457", name = "A", district = "B" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await issuer.PatchAsJsonAsync($"{Institutions}/{Institution}", new { isActive = false })).StatusCode);
    }

    private static async Task<int> CountAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<JsonElement>($"{Institutions}?{query}")).GetProperty("totalCount").GetInt32();
}
