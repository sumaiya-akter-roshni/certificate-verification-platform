using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace CertVerify.Api.Setup;

/// <summary>
/// Creates the first staff accounts, so there is someone who can log in:
/// a Super Admin from Seed:AdminEmail and Seed:AdminPassword, and, when Seed:DemoPassword is set, one demo
/// account per other role (approving needs a second person). Accounts that exist are left alone.
/// 2FA is set up at each first login.
/// </summary>
internal static class StaffSeeder
{
    public const string DemoIssuer = "issuer@certverify.test";
    public const string DemoApprover = "approver@certverify.test";
    public const string DemoAuditor = "auditor@certverify.test";

    public static async Task SeedStaffAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await CreateAsync(app.Configuration["Seed:AdminEmail"], app.Configuration["Seed:AdminPassword"], "First Admin", StaffRoles.SuperAdmin);

        var demoPassword = app.Configuration["Seed:DemoPassword"];
        await CreateAsync(DemoIssuer, demoPassword, "Demo Issuer", StaffRoles.Issuer);
        await CreateAsync(DemoApprover, demoPassword, "Demo Approver", StaffRoles.Approver);
        await CreateAsync(DemoAuditor, demoPassword, "Demo Auditor", StaffRoles.Auditor);

        async Task CreateAsync(string? email, string? password, string fullName, string role)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || await users.FindByEmailAsync(email) is not null)
            {
                return;
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            Check(await users.CreateAsync(user, password), email);
            Check(await users.AddToRoleAsync(user, role), email);
            app.Logger.LogInformation("Created {Role} {Email}", role, email);
        }
    }

    private static void Check(IdentityResult result, string email)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Could not create {email}: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
