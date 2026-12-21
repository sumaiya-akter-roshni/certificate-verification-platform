namespace CertVerify.Application.BulkUploads;

public enum UploadFileKind
{
    Xlsx,
    Csv,
}

public enum SheetProblem
{
    None,
    /// <summary>Not a workbook or CSV file that can be read, for example a damaged file or one with a password.</summary>
    Unreadable,
    /// <summary>More rows below the headings than the reader was asked to read.</summary>
    TooManyRows,
}

/// <summary>
/// The first sheet of a file: the cells of row 1 and every row below it that has a value.
/// A blank row is left out, but the next row keeps its number, so a number is the one the Issuer sees in Excel.
/// </summary>
public sealed record UploadSheet(IReadOnlyList<string> Headings, IReadOnlyList<SheetRow> Rows);

/// <summary>The cells as text, in the order of the headings: a number as Excel shows it, a date as year-month-day.</summary>
public sealed record SheetRow(int RowNumber, IReadOnlyList<string> Cells);

public sealed record SheetReadResult(UploadSheet? Sheet, SheetProblem Problem = SheetProblem.None);

/// <summary>Reads an uploaded .xlsx or .csv file (FR-BULK-02). Only the first sheet of a workbook is read.</summary>
public interface IUploadFileReader
{
    SheetReadResult Read(Stream content, UploadFileKind kind, int maxRows);
}
