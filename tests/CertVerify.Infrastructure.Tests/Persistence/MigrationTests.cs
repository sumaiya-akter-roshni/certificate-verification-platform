using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migrations_are_all_applied()
    {
        await using var db = postgres.CreateContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public void Model_has_no_changes_missing_from_the_migrations()
    {
        using var db = postgres.CreateContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Seed_data_has_the_four_roles_exams_and_institutions()
    {
        await using var db = postgres.CreateContext();

        var roles = await db.Roles.Select(r => r.Name).ToListAsync();

        Assert.Equal(StaffRoles.All.Order(), roles.Order()!);
        Assert.Equal(6, await db.Exams.CountAsync());
        Assert.True(await db.Institutions.CountAsync() >= 4);
    }
}
