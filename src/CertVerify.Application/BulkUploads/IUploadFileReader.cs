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
    /// <summary>More than <see cref="SheetLimits.MaxColumns"/> columns up to the last heading.</summary>
    TooManyColumns,
    /// <summary>
    /// A cell longer than <see cref="SheetLimits.MaxCellLength"/>; <see cref="SheetReadResult.RowNumber"/> says where, or is 0
    /// when the check before reading found a far longer text and its row is not known yet.
    /// </summary>
    CellTooLong,
    /// <summary>More rows, blank ones counted, than <see cref="SheetLimits.RowsReadPerAllowedRow"/> for each row that may be uploaded.</summary>
    TooManyBlankRows,
}

/// <summary>
/// What a sheet may hold, so that one file cannot use up the 256 MB of the host. The template has 11 columns and no
/// field is longer than 150 letters, so a real upload is far below these.
/// </summary>
public static class SheetLimits
{
    public const int MaxColumns = 50;
    public const int MaxCellLength = 1000;

    /// <summary>A blank row costs little, but a file of line breaks has millions: rows read at all, for each row that may be uploaded.</summary>
    public const int RowsReadPerAllowedRow = 10;
}

/// <summary>
/// The first sheet of a file: the cells of row 1 and every row below it that has a value.
/// A blank row is left out, but the next row keeps its number, so a number is the one the Issuer sees in Excel.
/// </summary>
public sealed record UploadSheet(IReadOnlyList<string> Headings, IReadOnlyList<SheetRow> Rows);

/// <summary>The cells as text, in the order of the headings: a number as Excel shows it, a date as year-month-day.</summary>
public sealed record SheetRow(int RowNumber, IReadOnlyList<string> Cells);

/// <summary>The sheet, or the problem and, for a cell that is too long, the number of its row (0 when not known).</summary>
public sealed record SheetReadResult(UploadSheet? Sheet, SheetProblem Problem = SheetProblem.None, int RowNumber = 0);

/// <summary>Reads an uploaded .xlsx or .csv file (FR-BULK-02). Only the first sheet of a workbook is read.</summary>
public interface IUploadFileReader
{
    SheetReadResult Read(Stream content, UploadFileKind kind, int maxRows);
}
