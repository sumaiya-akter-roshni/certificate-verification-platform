using System.Text.RegularExpressions;
using CertVerify.Application.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Persistence;

internal static partial class SaveChangesExtensions
{
    private const int DuplicateIndexKey = 2601;
    private const int DuplicateConstraintKey = 2627;

    // SQL Server names the index only inside the message. The text around it depends on the server's language, the name does not.
    [GeneratedRegex(@"'((?:IX|PK|AK)_\w+|\w+Index)'")]
    private static partial Regex IndexName();

    /// <summary>The database indexes behind the rules the use cases know.</summary>
    private static readonly Dictionary<string, string> Rules = new()
    {
        [Configurations.CertificateConfiguration.RollPerExamIndex] = UniqueRules.RollPerExam,
    };

    /// <summary>A unique rule of the database refused the save.</summary>
    public static bool IsDuplicate(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: DuplicateIndexKey or DuplicateConstraintKey };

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
        catch (DbUpdateException e) when (e.IsDuplicate())
        {
            var index = IndexName().Match(e.InnerException!.Message).Groups[1].Value;
            throw new UniqueConstraintException(Rules.GetValueOrDefault(index, index), e);
        }
    }
}
