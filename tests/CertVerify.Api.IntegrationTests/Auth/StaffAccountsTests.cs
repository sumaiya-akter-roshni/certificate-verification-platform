using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.Auth;

/// <summary>US-01: a Super Admin invites staff, changes their roles and switches accounts off.</summary>
public class StaffAccountsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/v1/users";
    private const string NewPassword = "Brand-New-Horse-7";
    private static int _counter;

    private static string NewEmail() => $"invited{Interlocked.Increment(ref _counter)}@deb.test";

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<(Guid Id, string Token)> InviteAsync(HttpClient admin, string email, params string[] roles)
    {
        var response = await admin.PostAsJsonAsync(Url, new { fullName = "Invited Person", email, roles });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await JsonAsync(response);
        return (body.GetProperty("id").GetGuid(), body.GetProperty("inviteToken").GetString()!);
    }

    private Task<HttpResponseMessage> AcceptAsync(string token, string password = NewPassword) =>
        api.CreateHttpsClient().PostAsJsonAsync("/api/v1/auth/invite/accept", new { token, password });

    /// <summary>First login of an invited person: the password, then the authenticator app.</summary>
    private async Task<HttpClient> FirstLoginAsync(string email)
    {
        var client = api.CreateHttpsClient();
        var login = await JsonAsync(await client.LoginAsync(email, NewPassword));
        Assert.True(login.GetProperty("requiresTwoFactorSetup").GetBoolean());
        var setupToken = login.GetProperty("setupToken").GetString();
        var setup = await JsonAsync(await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken }));
        var code = Totp.Code(setup.GetProperty("sharedKey").GetString()!);
        var enabled = await client.PostAsJsonAsync("/api/v1/auth/2fa/enable", new { setupToken, code });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await AuthClient.AccessTokenAsync(enabled));
        return client;
    }

    private static async Task<JsonElement> FindAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<JsonElement>($"{Url}?pageSize=100")).GetProperty("items").EnumerateArray().Single(u => u.GetProperty("email").GetString() == email);

    [Fact]
    public async Task An_invited_person_sets_a_password_and_2FA_and_can_work()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var email = NewEmail();

        var (_, token) = await InviteAsync(admin, email, StaffRoles.Issuer);
        Assert.Equal("Invited", (await FindAsync(admin, email)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(token)).StatusCode);
        var client = await FirstLoginAsync(email);

        await client.CreateDraftAsync();
        var person = await FindAsync(admin, email);
        Assert.Equal("Active", person.GetProperty("state").GetString());
        Assert.Equal(["Issuer"], person.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.NotEqual(JsonValueKind.Null, person.GetProperty("lastLoginAt").ValueKind);
    }

    [Fact]
    public async Task An_invitation_works_once_and_a_weak_password_does_not_use_it_up()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var (_, token) = await InviteAsync(admin, NewEmail(), StaffRoles.Auditor);

        var weak = await AcceptAsync(token, "short");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, weak.StatusCode);
        Assert.NotEmpty((await JsonAsync(weak)).GetProperty("errors").GetProperty("password").EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await AcceptAsync(token)).StatusCode);

        foreach (var bad in new[] { token, "", "not-a-token" })
        {
            var again = await AcceptAsync(bad, "Another-New-Horse-8");
            Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
            Assert.EndsWith("/invite-invalid", await AuthClient.ProblemTypeAsync(again));
        }
    }

    [Fact]
    public async Task Before_the_password_is_set_nobody_can_log_in_or_lock_the_account()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var email = NewEmail();
        var (id, _) = await InviteAsync(admin, email, StaffRoles.Auditor);
        var client = api.CreateHttpsClient();

        for (var i = 0; i < 6; i++)
        {
            Assert.EndsWith("/invalid-credentials", await AuthClient.ProblemTypeAsync(await client.LoginAsync(email, "any")));
        }

        Assert.Equal(0, await api.QueryAsync(db => db.Users.Where(u => u.Id == id).Select(u => u.AccessFailedCount).SingleAsync()));
    }

    [Fact]
    public async Task Name_email_and_role_are_required()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        var empty = await admin.PostAsJsonAsync(Url, new { });
        var wrong = await admin.PostAsJsonAsync(Url, new { fullName = " ", email = "no email", roles = new[] { "King" } });
        var strange = await admin.PostAsJsonAsync(Url, new { fullName = "", email = "o'brien@deb.test", roles = Array.Empty<string>() });

        foreach (var response in new[] { empty, wrong, strange })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal(["email", "fullName", "roles"], (await JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
        }
    }

    [Fact]
    public async Task An_email_has_only_one_account()
    {
        var (admin, user) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        var response = await admin.PostAsJsonAsync(Url, new { fullName = "Twin", email = user.Email.ToUpperInvariant(), roles = new[] { StaffRoles.Issuer } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.EndsWith("/email-taken", await AuthClient.ProblemTypeAsync(response));
    }

    [Fact]
    public async Task A_switched_off_account_is_out_until_it_is_switched_on()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var user = await api.CreateUserAsync(role: StaffRoles.Auditor);
        var client = api.CreateHttpsClient();
        var (access, refresh) = await client.SignInAsync(user);

        var off = await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { isActive = false });

        Assert.Equal("Off", (await JsonAsync(off)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.MeAsync(access)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(refresh)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync(user.Email, ApiFactory.Password)).StatusCode);

        (await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { isActive = true })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.MeAsync(access)).StatusCode); // the old session stays ended
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(user.Email, ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task A_changed_role_counts_at_once_and_is_written_down()
    {
        var (admin, adminUser) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var (client, user) = await api.SignedInAsync(StaffRoles.Auditor);

        (await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { roles = new[] { StaffRoles.Issuer, StaffRoles.Approver } })).EnsureSuccessStatusCode();

        await client.CreateDraftAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/audit-logs")).StatusCode);
        var entry = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityType == "User" && a.Action == "Update" && a.EntityId == user.Id.ToString()));
        Assert.Equal(adminUser.Id, entry.UserId);
        Assert.Contains("\"roles\":{\"from\":\"Auditor\",\"to\":\"Approver, Issuer\"}", entry.Details);

        var none = await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { roles = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, none.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PatchAsJsonAsync($"{Url}/{Guid.NewGuid()}", new { isActive = false })).StatusCode);
    }

    [Fact]
    public async Task Nobody_changes_their_own_account()
    {
        var (admin, user) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        foreach (var response in new[]
        {
            await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { isActive = false }),
            await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { roles = new[] { StaffRoles.Issuer } }),
            await admin.PostAsync($"{Url}/{user.Id}/invite", null),
        })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.EndsWith("/own-account", await AuthClient.ProblemTypeAsync(response));
        }
    }

    [Fact]
    public async Task Two_Super_Admins_cannot_remove_each_other_at_the_same_moment()
    {
        for (var round = 0; round < 5; round++)
        {
            var (first, firstUser) = await api.SignedInAsync(StaffRoles.SuperAdmin);
            var (second, secondUser) = await api.SignedInAsync(StaffRoles.SuperAdmin);

            var answers = await Task.WhenAll(
                first.PatchAsJsonAsync($"{Url}/{secondUser.Id}", new { isActive = false }),
                second.PatchAsJsonAsync($"{Url}/{firstUser.Id}", new { isActive = false }));

            var stillOn = await api.QueryAsync(db => db.Users.CountAsync(u => u.IsActive && (u.Id == firstUser.Id || u.Id == secondUser.Id)));
            Assert.Equal(1, stillOn);
            Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
            Assert.Single(answers, a => a.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized); // refused, not broken
        }
    }

    [Fact]
    public async Task A_new_invitation_ends_the_old_password_the_old_2FA_and_every_session()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var user = await api.CreateUserAsync(role: StaffRoles.Issuer);
        var client = api.CreateHttpsClient();
        var (access, refresh) = await client.SignInAsync(user);

        var token = (await JsonAsync(await admin.PostAsync($"{Url}/{user.Id}/invite", null))).GetProperty("inviteToken").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.MeAsync(access)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(refresh)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync(user.Email, ApiFactory.Password)).StatusCode);
        (await AcceptAsync(token)).EnsureSuccessStatusCode();
        await (await FirstLoginAsync(user.Email)).CreateDraftAsync();

        (await admin.PatchAsJsonAsync($"{Url}/{user.Id}", new { isActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Url}/{user.Id}/invite", null)).StatusCode);
    }

    [Fact]
    public async Task A_new_invitation_also_ends_a_login_that_is_half_done()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var email = NewEmail();
        var (id, first) = await InviteAsync(admin, email, StaffRoles.Approver);
        (await AcceptAsync(first)).EnsureSuccessStatusCode();
        var client = api.CreateHttpsClient();
        var setupToken = (await JsonAsync(await client.LoginAsync(email, NewPassword))).GetProperty("setupToken").GetString();

        var second = (await JsonAsync(await admin.PostAsync($"{Url}/{id}/invite", null))).GetProperty("inviteToken").GetString()!;

        // Whoever knew the old password must not connect their own phone, neither before nor after the new password is set.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken })).StatusCode);
        (await AcceptAsync(second)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { setupToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/2fa/enable", new { setupToken, code = "123456" })).StatusCode);
    }

    [Fact]
    public async Task Only_a_Super_Admin_may_see_or_change_accounts()
    {
        foreach (var role in new[] { StaffRoles.Issuer, StaffRoles.Approver, StaffRoles.Auditor })
        {
            var (client, user) = await api.SignedInAsync(role);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Url, new { fullName = "A", email = NewEmail(), roles = new[] { "SuperAdmin" } })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync($"{Url}/{user.Id}", new { roles = new[] { "SuperAdmin" } })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{Url}/{user.Id}/invite", null)).StatusCode);
        }
    }

    [Fact]
    public async Task The_audit_log_never_holds_an_invitation_or_a_password()
    {
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var (_, token) = await InviteAsync(admin, NewEmail(), StaffRoles.Auditor);
        (await AcceptAsync(token)).EnsureSuccessStatusCode();

        var details = await api.QueryAsync(db => db.AuditLogs.Select(a => a.Details).ToListAsync());

        Assert.DoesNotContain(details, d => d is not null && (d.Contains(token) || d.Contains(NewPassword)));
        Assert.Contains(details, d => d is not null && d.Contains("passwordSet"));
    }
}
