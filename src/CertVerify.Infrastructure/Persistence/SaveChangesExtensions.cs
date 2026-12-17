using CertVerify.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CertVerify.Infrastructure.Persistence;

internal static class SaveChangesExtensions
{
    private const string UniqueViolation = "23505";

    /// <summary>
    /// Saves, and turns database refusals into exceptions the Application layer understands:
    /// a broken unique index into <see cref="UniqueConstraintException"/>, a row changed by someone else into <see cref="ConcurrencyConflictException"/>.
    /// </summary>
    public static async Task SaveChangesOrThrowUniqueAsync(this DbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            throw new ConcurrencyConflictException(e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: UniqueViolation } postgres)
        {
            throw new UniqueConstraintException(postgres.ConstraintName ?? "", e);
        }
    }
}
