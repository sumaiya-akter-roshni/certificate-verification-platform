using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace CertVerify.Api.Development;

/// <summary>
/// Development only: creates the first Super Admin from Seed:AdminEmail and Seed:AdminPassword
/// (user-secrets), so there is someone who can log in. 2FA is set up at that first login.
/// </summary>
internal static class DevelopmentAdminSeeder
{
    public static async Task SeedAdminAsync(this WebApplication app)
    {
        var email = app.Configuration["Seed:AdminEmail"];
        var password = app.Configuration["Seed:AdminPassword"];
        if (!app.Environment.IsDevelopment() || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Development Admin",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var created = await users.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the development admin: " + string.Join(" ", created.Errors.Select(e => e.Description)));
        }

        await users.AddToRoleAsync(admin, StaffRoles.SuperAdmin);
        app.Logger.LogInformation("Created development Super Admin {Email}", email);
    }
}
