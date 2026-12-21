using System.Net;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>An access token lasts 15 minutes, but what a person may do is asked again with every request.</summary>
public class AccessRemovedTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string AuditLogs = "/api/v1/audit-logs";

    private async Task ChangeAsync(TestUser user, Func<UserManager<ApplicationUser>, ApplicationUser, Task> change)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await change(users, (await users.FindByIdAsync(user.Id.ToString()))!);
    }

    [Fact]
    public async Task A_switched_off_account_is_out_at_once()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Auditor);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(AuditLogs)).StatusCode);

        await api.QueryAsync(db => db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(AuditLogs)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task A_removed_role_is_gone_at_once_and_a_new_one_works_at_once()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Auditor);

        await ChangeAsync(user, async (users, u) =>
        {
            await users.RemoveFromRoleAsync(u, StaffRoles.Auditor);
            await users.AddToRoleAsync(u, StaffRoles.Issuer);
        });

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AuditLogs)).StatusCode);
        await client.CreateDraftAsync();
    }

    [Fact]
    public async Task A_new_password_ends_every_older_access_token()
    {
        var (client, user) = await api.SignedInAsync(StaffRoles.Auditor);

        await ChangeAsync(user, (users, u) => users.ChangePasswordAsync(u, ApiFactory.Password, "Another-Horse-43"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me")).StatusCode);
    }
}
