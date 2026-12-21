using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Tests.Support;

internal static class DbAssert
{
    public const int UniqueViolation = 2601;
    public const int CheckViolation = 547;
    public const int IssuedCannotBeDeleted = 50001;
    public const int IssuedOnlyToRevoked = 50002;
    public const int IssuedCannotBeChanged = 50003;
    public const int AppendOnly = 37359;
    public const int PermissionDenied = 229;

    /// <summary>Saving must fail with this SQL Server error; returns it for more checks.</summary>
    public static async Task<SqlException> SaveFailsAsync(DbContext db, int number)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var sql = Assert.IsType<SqlException>(error.InnerException);
        Assert.Equal(number, sql.Number);
        return sql;
    }

    public static async Task<SqlException> SqlFailsAsync(Func<Task> action, int number)
    {
        var sql = await Assert.ThrowsAsync<SqlException>(action);
        Assert.Equal(number, sql.Number);
        return sql;
    }
}
