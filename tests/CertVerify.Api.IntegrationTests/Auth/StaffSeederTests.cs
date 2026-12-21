using System.Net;
using System.Net.Http.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>The first staff accounts (Seed:* settings).</summary>
public class StaffSeederTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private WebApplicationFactory<Program> App(string environment, string prefix) => api.WithWebHostBuilder(web =>
    {
        web.UseEnvironment(environment);
        web.UseSetting("Seed:AdminEmail", $"{prefix}@certverify.test");
        web.UseSetting("Seed:AdminPassword", ApiFactory.Password);
        web.UseSetting("Seed:DemoPassword", ApiFactory.Password);
    });

    private Task<Dictionary<string, string>> RolesAsync() => api.QueryAsync(db => (
        from user in db.Users
        join link in db.UserRoles on user.Id equals link.UserId
        join role in db.Roles on link.RoleId equals role.Id
        select new { user.Email, role.Name }).ToDictionaryAsync(x => x.Email!, x => x.Name!));

    [Fact]
    public async Task Development_gets_one_account_per_role_and_a_second_start_changes_nothing()
    {
        for (var start = 0; start < 2; start++)
        {
            await using var app = App("Development", "first");
            var login = await api.CreateHttpsClient(app).PostAsJsonAsync("/api/v1/auth/login", new { email = "approver@certverify.test", password = ApiFactory.Password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        var roles = await RolesAsync();
        Assert.Equal(StaffRoles.SuperAdmin, roles["first@certverify.test"]);
        Assert.Equal(StaffRoles.Issuer, roles["issuer@certverify.test"]);
        Assert.Equal(StaffRoles.Approver, roles["approver@certverify.test"]);
        Assert.Equal(StaffRoles.Auditor, roles["auditor@certverify.test"]);
    }

    [Fact]
    public async Task Starting_the_API_in_production_never_creates_accounts()
    {
        await using var app = App("Production", "production");
        await api.CreateHttpsClient(app).GetAsync("/health");

        Assert.DoesNotContain("production@certverify.test", await RolesAsync());
    }
}
