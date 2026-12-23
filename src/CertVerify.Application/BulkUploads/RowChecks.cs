using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;

namespace CertVerify.Application.BulkUploads;

/// <summary>One row of an uploaded file: its row number in the sheet (the headings are row 1) and its cells by column name.</summary>
public sealed record UploadRow(int RowNumber, IReadOnlyDictionary<string, string> Cells);

/// <summary>A wrong cell of the file.</summary>
/// <param name="RowNumber">The number of the row in the sheet. The headings are row 1.</param>
/// <param name="Column">The heading of the column, for example `GPA`.</param>
/// <param name="Message">What is wrong with it.</param>
public sealed record RowError(int RowNumber, string Column, string Message);

/// <summary>A row that passed every check: the draft it becomes.</summary>
public sealed record ValidRow(int RowNumber, ExamItem Exam, DraftFields Fields);

/// <summary>The rows of a file after the checks. A row is either valid or has at least one error, never both.</summary>
/// <summary>A class and not a record: a copy made with <c>with</c> would skip the sorting below.</summary>
public sealed class RowChecks
{
    private static readonly Dictionary<string, int> ColumnOrder =
        UploadColumns.All.Select((column, index) => (column.Name, index)).ToDictionary(c => c.Name, c => c.index);

    public RowChecks(IEnumerable<ValidRow> valid, IEnumerable<RowError> errors)
    {
        Valid = [.. valid.OrderBy(row => row.RowNumber)];
        Errors = [.. errors.OrderBy(error => error.RowNumber).ThenBy(error => ColumnOrder.GetValueOrDefault(error.Column, int.MaxValue))];
    }

    public IReadOnlyList<ValidRow> Valid { get; }

    /// <summary>By row, then in the order of the template's columns.</summary>
    public IReadOnlyList<RowError> Errors { get; }

    public int InvalidRows => Errors.Select(error => error.RowNumber).Distinct().Count();

    /// <summary>Moves the valid rows whose exam and roll are already saved as a certificate to the errors.</summary>
    public RowChecks WithoutSaved(IReadOnlySet<(Guid ExamId, string RollNo)> saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var taken = Valid.Where(row => saved.Contains((row.Exam.Id, row.Fields.RollNo!))).ToList();
        return new RowChecks(
            Valid.Except(taken),
            Errors.Concat(taken.Select(row => new RowError(row.RowNumber, UploadColumns.RollNo, DraftChecks.DuplicateMessage(row.Exam, row.Fields.RollNo!)))));
    }
}
