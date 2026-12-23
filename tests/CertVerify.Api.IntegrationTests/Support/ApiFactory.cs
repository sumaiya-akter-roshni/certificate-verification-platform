using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Identity;
using CertVerify.Infrastructure.Persistence;
using CertVerify.Tests.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>The real API with its own database on a real SQL Server in Docker.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestSigningKey = "test-only-signing-key-0123456789-abcdefghij";
    public const string Password = "Correct-Horse-42";
    public const string CertificateKid = "deb-test-01";

    /// <summary>The Board key the API signs certificates with in tests; its public half checks the signatures.</summary>
    public static System.Security.Cryptography.ECDsa CertificateKey { get; } =
        System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);

    private int _userCounter;

    public TestDatabase Database { get; private set; } = default!;

    public async Task InitializeAsync() => Database = await TestSqlServer.NewDatabaseAsync();

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:CertVerify", Database.Application);
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("RateLimits:LoginPerMinute", "1000");
        builder.UseSetting("RateLimits:PublicPerMinute", "1000");
        builder.UseSetting("RateLimits:SessionPerMinute", "1000");
        builder.UseSetting("Ledger:CheckEveryNight", "false"); // tests start the check themselves
        builder.UseSetting("RateLimits:TotalPerMinute", "100000");
        builder.UseSetting("Signing:Kid", CertificateKid);
        builder.UseSetting("Signing:PrivateKeyPem", CertificateKey.ExportPkcs8PrivateKeyPem());

        // While developing, .NET adds the exception to a 400. The tests want the answer of a real server.
        builder.ConfigureServices(services => services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false));
    }

    /// <summary>A client without cookies. It also checks that every answer is as the API description says.</summary>
    public HttpClient CreateHttpsClient(WebApplicationFactory<Program>? factory = null)
    {
        var app = factory ?? this;
        return app.CreateDefaultClient(new Uri("https://localhost"), new DescribedAnswers(app.Services));
    }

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
    /// Changes the database the way an attacker with the owner's rights could: with the guard trigger switched off.
    /// </summary>
    public async Task TamperAsync(Func<CertVerifyDbContext, Task> change)
    {
        await using var db = TestSqlServer.CreateContext(Database.Owner);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("DISABLE TRIGGER Certificates_GuardIssued ON Certificates");
        await change(db);
        await db.Database.ExecuteSqlRawAsync("ENABLE TRIGGER Certificates_GuardIssued ON Certificates");
        await transaction.CommitAsync();
    }

    /// <summary>
    /// The same for ledger rows. SQL Server never changes a row of an append-only table, so the attacker has to put
    /// a normal table with the same rows in its place first.
    /// </summary>
    public Task TamperLedgerAsync(Func<CertVerifyDbContext, Task> change) => TamperAsync(async db =>
    {
        await db.Database.ExecuteSqlRawAsync("""
            SELECT * INTO CopiedEntries FROM LedgerEntries;
            DROP TABLE LedgerEntries;
            EXEC sp_rename 'CopiedEntries', 'LedgerEntries';
            """);
        await change(db);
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
