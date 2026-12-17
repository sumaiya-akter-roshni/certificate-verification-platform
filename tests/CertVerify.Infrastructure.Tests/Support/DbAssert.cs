using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CertVerify.Infrastructure.Tests.Support;

internal static class DbAssert
{
    public const string UniqueViolation = "23505";
    public const string CheckViolation = "23514";
    public const string RaisedByTrigger = "P0001";
    public const string PermissionDenied = "42501";

    /// <summary>Saving must fail with this PostgreSQL error; returns it for more checks.</summary>
    public static async Task<PostgresException> SaveFailsAsync(DbContext db, string sqlState)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(sqlState, postgres.SqlState);
        return postgres;
    }

    public static async Task<PostgresException> SqlFailsAsync(Func<Task> action, string sqlState)
    {
        var postgres = await Assert.ThrowsAsync<PostgresException>(action);
        Assert.Equal(sqlState, postgres.SqlState);
        return postgres;
    }
}
