using System.Data;
using CertVerify.Application.BulkUploads;
using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;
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

    public async Task<bool> StartImportAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.BulkUploads
            .Where(u => u.Id == id
                && (u.Status == BulkUploadStatus.Previewed || u.Status == BulkUploadStatus.Failed)
                && u.ValidRows > u.ImportedRows + u.SkippedRows)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Status, BulkUploadStatus.Importing), cancellationToken) == 1;

    public async Task<IReadOnlyList<Guid>> ImportingAsync(CancellationToken cancellationToken = default) =>
        await db.BulkUploads.AsNoTracking()
            .Where(u => u.Status == BulkUploadStatus.Importing)
            .OrderBy(u => u.UploadedAt)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    /// <summary>UPDLOCK holds the row until the transaction ends; a second server waits, then sees the rows that are left.</summary>
    public Task<BulkUpload?> FindForImportAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.BulkUploads
            .FromSql($"SELECT * FROM BulkUploads WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<BulkUploadRow>> NextRowsAsync(Guid id, int count, CancellationToken cancellationToken = default) =>
        await db.BulkUploadRows.AsNoTracking()
            .Where(r => r.BulkUploadId == id)
            .OrderBy(r => r.RowNumber)
            .Take(count)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<int>> RowsWithSavedRollAsync(Guid id, int lastRow, CancellationToken cancellationToken = default) =>
        (await (
                from r in db.BulkUploadRows
                where r.BulkUploadId == id && r.RowNumber <= lastRow
                join c in db.Certificates on new { r.ExamId, r.RollNo } equals new { c.ExamId, c.RollNo }
                select r.RowNumber)
            .ToListAsync(cancellationToken))
        .ToHashSet();

    public async Task ImportRowsAsync(
        Guid id, int lastRow, IReadOnlyList<Certificate> drafts, IReadOnlyList<BulkUploadRowError> skipped, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(skipped);
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction() as SqlTransaction
            ?? throw new InvalidOperationException("The drafts of an import are saved in the transaction that removes its rows.");
        var connection = (SqlConnection)db.Database.GetDbConnection();
        await CopyAsync(connection, transaction, TableOf<Certificate>(), DraftsTable(drafts), cancellationToken);
        await CopyAsync(connection, transaction, TableOf<BulkUploadRowError>(), ErrorsTable(skipped), cancellationToken);
        await db.BulkUploadRows.Where(r => r.BulkUploadId == id && r.RowNumber <= lastRow).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<bool> HasRowsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.BulkUploadRows.AnyAsync(r => r.BulkUploadId == id, cancellationToken);

    public Task MarkFailedAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.BulkUploads
            .Where(u => u.Id == id && u.Status == BulkUploadStatus.Importing)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Status, BulkUploadStatus.Failed), cancellationToken);

    /// <summary>
    /// One UPDATE for all the drafts. The certificate table has a trigger, so OUTPUT has to go INTO a table variable.
    /// Every value in braces is sent as a parameter, so the table name is written out.
    /// </summary>
    public async Task<IReadOnlyList<SentDraft>> SubmitDraftsAsync(Guid id, Guid creatorId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        const short draft = (short)CertificateStatus.Draft;
        const short pending = (short)CertificateStatus.PendingApproval;
        return await db.Database.SqlQuery<SentDraft>(
                $"""
                DECLARE @sent TABLE (Id uniqueidentifier, RollNo nvarchar(20), WasRejected bit);
                UPDATE Certificates
                SET Status = {pending}, SubmittedAt = {now}, UpdatedAt = {now}, RejectionReason = NULL
                OUTPUT inserted.Id, inserted.RollNo, CASE WHEN deleted.RejectionReason IS NULL THEN 0 ELSE 1 END INTO @sent
                WHERE BulkUploadId = {id} AND CreatedById = {creatorId} AND Status = {draft};
                SELECT Id, RollNo, WasRejected FROM @sent;
                """)
            .ToListAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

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

    /// <summary>
    /// The columns a new draft has; the others stay empty until it is approved. RowVersion is filled in by SQL Server.
    /// </summary>
    private static DataTable DraftsTable(IReadOnlyList<Certificate> drafts)
    {
        var table = new DataTable { Locale = System.Globalization.CultureInfo.InvariantCulture };
        table.Columns.Add(nameof(Certificate.Id), typeof(Guid));
        table.Columns.Add(nameof(Certificate.ExamId), typeof(Guid));
        table.Columns.Add(nameof(Certificate.InstitutionId), typeof(Guid));
        table.Columns.Add(nameof(Certificate.RollNo), typeof(string));
        table.Columns.Add(nameof(Certificate.RegistrationNo), typeof(string));
        table.Columns.Add(nameof(Certificate.StudentName), typeof(string));
        table.Columns.Add(nameof(Certificate.FatherName), typeof(string));
        table.Columns.Add(nameof(Certificate.MotherName), typeof(string));
        table.Columns.Add(nameof(Certificate.DateOfBirth), typeof(DateTime));
        table.Columns.Add(nameof(Certificate.StudentGroup), typeof(short));
        table.Columns.Add(nameof(Certificate.Gpa), typeof(decimal));
        table.Columns.Add(nameof(Certificate.Status), typeof(short));
        table.Columns.Add(nameof(Certificate.BulkUploadId), typeof(Guid));
        table.Columns.Add(nameof(Certificate.CreatedById), typeof(Guid));
        table.Columns.Add(nameof(Certificate.CreatedAt), typeof(DateTimeOffset));
        foreach (var c in drafts)
        {
            table.Rows.Add(
                c.Id, c.ExamId, c.InstitutionId, c.RollNo, c.RegistrationNo, c.StudentName, c.FatherName, c.MotherName,
                c.DateOfBirth.ToDateTime(TimeOnly.MinValue), (short)c.StudentGroup, c.Gpa, (short)c.Status, c.BulkUploadId, c.CreatedById, c.CreatedAt);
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
