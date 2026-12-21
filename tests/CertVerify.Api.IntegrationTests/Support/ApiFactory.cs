using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>The real API on a real PostgreSQL 16 in Docker.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestSigningKey = "test-only-signing-key-0123456789-abcdefghij";
    public const string Password = "Correct-Horse-42";
    public const string CertificateKid = "deb-test-01";

    /// <summary>The Board key the API signs certificates with in tests; its public half checks the signatures.</summary>
    public static System.Security.Cryptography.ECDsa CertificateKey { get; } =
        System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private int _userCounter;

    /// <summary>The database server itself, for tests that run scripts on it.</summary>
    public PostgreSqlContainer Postgres => _postgres;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = new CertVerifyDbContext(
            new DbContextOptionsBuilder<CertVerifyDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:CertVerify", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("RateLimits:LoginPerMinute", "1000");
        builder.UseSetting("RateLimits:PublicPerMinute", "1000");
        builder.UseSetting("RateLimits:TotalPerMinute", "100000");
        builder.UseSetting("Signing:Kid", CertificateKid);
        builder.UseSetting("Signing:PrivateKeyPem", CertificateKey.ExportPkcs8PrivateKeyPem());
    }

    public HttpClient CreateHttpsClient(WebApplicationFactory<Program>? factory = null) =>
        (factory ?? this).CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    /// <summary>Creates a staff user. With 2FA on, returns the authenticator key so tests can make codes.</summary>
    public async Task<TestUser> CreateUserAsync(bool twoFactor = true, bool active = true, string role = StaffRoles.Issuer)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"staff{Interlocked.Increment(ref _userCounter)}@deb.test";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = "Test Staff",
            IsActive = active,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        Check(await users.CreateAsync(user, Password));
        Check(await users.AddToRoleAsync(user, role));

        string? key = null;
        if (twoFactor)
        {
            Check(await users.ResetAuthenticatorKeyAsync(user));
            key = await users.GetAuthenticatorKeyAsync(user);
            Check(await users.SetTwoFactorEnabledAsync(user, true));
        }

        return new TestUser(user.Id, email, key);
    }

    /// <summary>
    /// Changes the database the way an attacker with full database access could: as superuser, with the
    /// guard triggers switched off for this one transaction.
    /// </summary>
    public Task TamperAsync(Func<CertVerifyDbContext, Task> change) => QueryAsync(async db =>
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await change(db);
        await transaction.CommitAsync();
        return 0;
    });

    public async Task<T> QueryAsync<T>(Func<CertVerifyDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<CertVerifyDbContext>());
    }

    private static void Check(IdentityResult result) =>
        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));
}

public sealed record TestUser(Guid Id, string Email, string? AuthenticatorKey);
