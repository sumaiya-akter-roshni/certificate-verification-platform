using System.Data;
using CertVerify.Application.BulkUploads;
using CertVerify.Domain.BulkUploads;
using CertVerify.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CertVerify.Infrastructure.BulkUploads;

/// <summary>
/// The upload itself is saved by EF Core. Its rows go in with SqlBulkCopy: this context sends one command per row
/// (see <see cref="CertVerifyDbContext"/>), which for 10,000 rows would take thousands of round trips.
/// </summary>
internal sealed class BulkUploadRepository(CertVerifyDbContext db) : IBulkUploadRepository
{
    public async Task AddAsync(BulkUpload upload, CancellationToken cancellationToken = default)
    {
        db.BulkUploads.Add(upload);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRowsAsync(IReadOnlyList<BulkUploadRow> rows, IReadOnlyList<BulkUploadRowError> errors, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(errors);
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction() as SqlTransaction
            ?? throw new InvalidOperationException("The rows of an upload are saved in the transaction that saves the upload.");
        var connection = (SqlConnection)db.Database.GetDbConnection();
        await CopyAsync(connection, transaction, TableOf<BulkUploadRow>(), RowsTable(rows), cancellationToken);
        await CopyAsync(connection, transaction, TableOf<BulkUploadRowError>(), ErrorsTable(errors), cancellationToken);
    }

    /// <summary>With its schema: SqlBulkCopy would otherwise look in the default schema of the database user.</summary>
    private string TableOf<T>()
    {
        var entity = db.Model.FindEntityType(typeof(T))!;
        return $"[{entity.GetSchema() ?? db.Model.GetDefaultSchema() ?? "dbo"}].[{entity.GetTableName()}]";
    }

    private static async Task CopyAsync(SqlConnection connection, SqlTransaction transaction, string table, DataTable data, CancellationToken cancellationToken)
    {
        if (data.Rows.Count == 0)
        {
            return;
        }

        // CHECK_CONSTRAINTS: the foreign keys and the GPA range are checked as for any INSERT. Without it SQL Server
        // skips them and asks the database user for ALTER TABLE, which the API's user does not have.
        using var copy = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction)
        {
            DestinationTableName = table,
            BulkCopyTimeout = 120,
        };
        foreach (DataColumn column in data.Columns)
        {
            copy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        await copy.WriteToServerAsync(data, cancellationToken);
    }

    private static DataTable RowsTable(IReadOnlyList<BulkUploadRow> rows)
    {
        var table = new DataTable { Locale = System.Globalization.CultureInfo.InvariantCulture };
        table.Columns.Add(nameof(BulkUploadRow.BulkUploadId), typeof(Guid));
        table.Columns.Add(nameof(BulkUploadRow.RowNumber), typeof(int));
        table.Columns.Add(nameof(BulkUploadRow.ExamId), typeof(Guid));
        table.Columns.Add(nameof(BulkUploadRow.InstitutionId), typeof(Guid));
        table.Columns.Add(nameof(BulkUploadRow.RollNo), typeof(string));
        table.Columns.Add(nameof(BulkUploadRow.RegistrationNo), typeof(string));
        table.Columns.Add(nameof(BulkUploadRow.StudentGroup), typeof(short));
        table.Columns.Add(nameof(BulkUploadRow.Gpa), typeof(decimal));
        table.Columns.Add(nameof(BulkUploadRow.StudentName), typeof(string));
        table.Columns.Add(nameof(BulkUploadRow.FatherName), typeof(string));
        table.Columns.Add(nameof(BulkUploadRow.MotherName), typeof(string));
        table.Columns.Add(nameof(BulkUploadRow.DateOfBirth), typeof(DateTime));
        foreach (var row in rows)
        {
            table.Rows.Add(
                row.BulkUploadId, row.RowNumber, row.ExamId, row.InstitutionId, row.RollNo, row.RegistrationNo, (short)row.StudentGroup,
                row.Gpa, row.StudentName, row.FatherName, row.MotherName, row.DateOfBirth.ToDateTime(TimeOnly.MinValue));
        }

        return table;
    }

    /// <summary>Without Id: SQL Server numbers the errors in the order they are sent, which is the order of the preview.</summary>
    private static DataTable ErrorsTable(IReadOnlyList<BulkUploadRowError> errors)
    {
        var table = new DataTable { Locale = System.Globalization.CultureInfo.InvariantCulture };
        table.Columns.Add(nameof(BulkUploadRowError.BulkUploadId), typeof(Guid));
        table.Columns.Add(nameof(BulkUploadRowError.RowNumber), typeof(int));
        table.Columns.Add(nameof(BulkUploadRowError.ColumnName), typeof(string));
        table.Columns.Add(nameof(BulkUploadRowError.Message), typeof(string));
        foreach (var error in errors)
        {
            table.Rows.Add(error.BulkUploadId, error.RowNumber, error.ColumnName, error.Message);
        }

        return table;
    }
}
