using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using CertVerify.Application.BulkUploads;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace CertVerify.Infrastructure.BulkUploads;

/// <summary>
/// Reads an upload with ExcelDataReader one row at a time, so a large file is never held as a whole sheet.
/// It stops at the first row past the limit.
/// </summary>
internal sealed class UploadFileReader : IUploadFileReader
{
    /// <summary>
    /// A workbook is a zip file. A real upload of 10,000 rows unpacks to a few megabytes. One that would unpack
    /// to more than this is refused before it is unpacked: the host has 256 MB of memory.
    /// </summary>
    public const long MaxUnpackedBytes = 64L * 1024 * 1024;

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
        catch (Exception e) when (e is ExcelReaderException or InvalidDataException or XmlException or FormatException)
        {
            // A damaged file, a workbook with a password, or a zip file that holds no workbook.
            return new SheetReadResult(null, SheetProblem.Unreadable);
        }
    }

    private static SheetReadResult ReadFirstSheet(IExcelDataReader reader, int maxRows)
    {
        if (!reader.Read())
        {
            return new SheetReadResult(new UploadSheet([], []));
        }

        var headings = Cells(reader, reader.FieldCount);
        var width = headings.Length;
        while (width > 0 && string.IsNullOrWhiteSpace(headings[width - 1]))
        {
            width--; // Excel often keeps empty columns that were once formatted.
        }

        var rows = new List<SheetRow>();
        var rowNumber = 1;
        while (reader.Read())
        {
            rowNumber++;
            var cells = Cells(reader, width);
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

        return new SheetReadResult(new UploadSheet(headings[..width], rows));
    }

    private static string[] Cells(IExcelDataReader reader, int width)
    {
        var cells = new string[width];
        for (var i = 0; i < width; i++)
        {
            cells[i] = i < reader.FieldCount ? Text(reader.GetValue(i)) : "";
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

    /// <summary>Adds up the sizes the zip file gives for its parts, then goes back to the start of the file.</summary>
    private static bool UnpacksSmallEnough(Stream content)
    {
        var start = content.Position;
        long total = 0;
        using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
        {
            foreach (var entry in zip.Entries)
            {
                total += entry.Length;
                if (total > MaxUnpackedBytes)
                {
                    return false;
                }
            }
        }

        content.Position = start;
        return true;
    }
}
