using System.Globalization;
using System.IO.Compression;
using System.Text;
using CertVerify.Application.BulkUploads;
using ExcelDataReader;
using Microsoft.Extensions.Logging;

namespace CertVerify.Infrastructure.BulkUploads;

/// <summary>
/// Reads an upload with ExcelDataReader one row at a time, and keeps only the columns up to the last heading.
/// It stops at the first row past a limit (<see cref="SheetLimits"/>): the host has 256 MB of memory.
/// </summary>
internal sealed partial class UploadFileReader(ILogger<UploadFileReader> logger) : IUploadFileReader
{
    /// <summary>
    /// A workbook is a zip file. A real upload of 10,000 rows unpacks to a few megabytes (see the tests); one that would
    /// unpack to more than these is refused before it is unpacked. The reader keeps all shared strings in memory as
    /// .NET text, two bytes a letter, so they have the smallest limit.
    /// </summary>
    public const long MaxUnpackedBytes = 24L * 1024 * 1024;
    public const long MaxPartBytes = 16L * 1024 * 1024;
    public const long MaxSharedStringsBytes = 8L * 1024 * 1024;
    public const int MaxParts = 200;

    private const string SharedStrings = "xl/sharedStrings.xml";

    /// <summary>
    /// A CSV file without a byte order mark that is not UTF-8 is read as Windows-1252, the code page Excel saves
    /// CSV files in. .NET has that code page only through this provider, and the reader's settings look it up as soon
    /// as they are created, for a workbook too: without it every upload would fail.
    /// </summary>
    static UploadFileReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public SheetReadResult Read(Stream content, UploadFileKind kind, int maxRows)
    {
        ArgumentNullException.ThrowIfNull(content);
        var configuration = new ExcelReaderConfiguration { LeaveOpen = true };
        try
        {
            if (kind == UploadFileKind.Xlsx && !UnpacksSmallEnough(content))
            {
                return new SheetReadResult(null, SheetProblem.Unreadable);
            }

            using var reader = kind == UploadFileKind.Xlsx
                ? ExcelReaderFactory.CreateOpenXmlReader(content, configuration)
                : ExcelReaderFactory.CreateCsvReader(content, configuration);
            return ReadFirstSheet(reader, maxRows);
        }
        catch (Exception e) when (e is not (OperationCanceledException or OutOfMemoryException))
        {
            // A damaged file, a workbook with a password, a zip file that holds no workbook, or XML the reader
            // cannot follow (it throws more than its own exceptions, for example OverflowException).
            LogUnreadable(logger, kind, e.GetType().Name, e.Message);
            return new SheetReadResult(null, SheetProblem.Unreadable);
        }
    }

    private static SheetReadResult ReadFirstSheet(IExcelDataReader reader, int maxRows)
    {
        if (!reader.Read())
        {
            return new SheetReadResult(new UploadSheet([], []));
        }

        // Excel often keeps empty columns that were once formatted: the sheet ends at the last heading.
        var width = reader.FieldCount;
        while (width > 0 && string.IsNullOrWhiteSpace(Text(reader.GetValue(width - 1))))
        {
            width--;
        }

        if (width > SheetLimits.MaxColumns)
        {
            return new SheetReadResult(null, SheetProblem.TooManyColumns);
        }

        var rowNumber = 1;
        var headings = Cells(reader, width);
        if (headings is null)
        {
            return new SheetReadResult(null, SheetProblem.CellTooLong, rowNumber);
        }

        var rows = new List<SheetRow>();
        var maxRowsRead = (long)maxRows * SheetLimits.RowsReadPerAllowedRow;
        while (reader.Read())
        {
            rowNumber++;
            if (rowNumber - 1 > maxRowsRead)
            {
                return new SheetReadResult(null, SheetProblem.TooManyBlankRows);
            }

            var cells = Cells(reader, width);
            if (cells is null)
            {
                return new SheetReadResult(null, SheetProblem.CellTooLong, rowNumber);
            }

            if (Array.TrueForAll(cells, string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (rows.Count == maxRows)
            {
                return new SheetReadResult(null, SheetProblem.TooManyRows);
            }

            rows.Add(new SheetRow(rowNumber, cells));
        }

        return new SheetReadResult(new UploadSheet(headings, rows));
    }

    /// <summary>The cells of the current row up to <paramref name="width"/>; null when one is longer than any field.</summary>
    private static string[]? Cells(IExcelDataReader reader, int width)
    {
        var cells = new string[width];
        for (var i = 0; i < width; i++)
        {
            cells[i] = i < reader.FieldCount ? Text(reader.GetValue(i)) : "";
            if (cells[i].Length > SheetLimits.MaxCellLength)
            {
                return null;
            }
        }

        return cells;
    }

    /// <summary>A number with the 15 digits Excel keeps, so 0.1 + 0.2 is "0.3"; a date without its time.</summary>
    private static string Text(object? value) => value switch
    {
        null or DBNull => "",
        string text => text,
        double number => number.ToString("G15", CultureInfo.InvariantCulture),
        DateTime date when date.TimeOfDay == TimeSpan.Zero => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        bool flag => flag ? "TRUE" : "FALSE",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };

    /// <summary>
    /// Checks the sizes the zip file gives for its parts, then goes back to the start of the file. The sizes cannot
    /// lie: .NET unpacks a part only up to the size its header gives.
    /// </summary>
    private static bool UnpacksSmallEnough(Stream content)
    {
        var start = content.Position;
        using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (zip.Entries.Count > MaxParts)
            {
                return false;
            }

            long total = 0;
            foreach (var entry in zip.Entries)
            {
                total += entry.Length;
                var partLimit = entry.FullName.Equals(SharedStrings, StringComparison.OrdinalIgnoreCase) ? MaxSharedStringsBytes : MaxPartBytes;
                if (entry.Length > partLimit || total > MaxUnpackedBytes)
                {
                    return false;
                }
            }
        }

        content.Position = start;
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An uploaded {Kind} file could not be read: {ExceptionType}: {Reason}")]
    private static partial void LogUnreadable(ILogger logger, UploadFileKind kind, string exceptionType, string reason);
}
