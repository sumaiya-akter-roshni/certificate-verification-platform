using System.IO.Compression;
using System.Text;
using CertVerify.Application.BulkUploads;
using CertVerify.Infrastructure.BulkUploads;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;

namespace CertVerify.Infrastructure.Tests.BulkUploads;

/// <summary>FR-BULK-02: the first sheet of an .xlsx file or a .csv file becomes headings and rows of text.</summary>
public class UploadFileReaderTests
{
    private readonly UploadFileReader _reader = new(NullLogger<UploadFileReader>.Instance);

    /// <summary>Far less than the file itself: what refusing a file may cost, counted on the thread that reads it.</summary>
    private const long SmallAllocation = 2 * 1024 * 1024;

    private static (SheetReadResult Result, long Allocated) Measured(Func<SheetReadResult> read)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = read();
        return (result, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private UploadSheet Read(byte[] content, UploadFileKind kind, int maxRows = 100)
    {
        var result = _reader.Read(new MemoryStream(content), kind, maxRows);
        Assert.Equal(SheetProblem.None, result.Problem);
        return result.Sheet!;
    }

    private static byte[] Workbook(Action<IXLWorkbook> fill)
    {
        using var workbook = new XLWorkbook();
        fill(workbook);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string TestFile(string name) => Path.Combine(AppContext.BaseDirectory, "testdata", name);

    [Fact]
    public void A_csv_file_gives_its_headings_and_rows_numbered_as_in_excel()
    {
        var sheet = Read(Encoding.UTF8.GetBytes("RollNo,StudentName\n104520,Nusrat Jahan\n104521,\"Karim, Abdul\"\n"), UploadFileKind.Csv);

        Assert.Equal(["RollNo", "StudentName"], sheet.Headings);
        Assert.Equal([new SheetRow(2, ["104520", "Nusrat Jahan"]), new SheetRow(3, ["104521", "Karim, Abdul"])], sheet.Rows, RowComparer.Instance);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bangla_names_in_a_utf8_csv_are_read_with_or_without_a_byte_order_mark(bool bom)
    {
        var text = Encoding.UTF8.GetBytes("StudentName\nনুসরাত জাহান\n");
        var sheet = Read(bom ? [.. Encoding.UTF8.Preamble, .. text] : text, UploadFileKind.Csv);

        Assert.Equal("নুসরাত জাহান", Assert.Single(sheet.Rows).Cells[0]);
    }

    [Fact]
    public void A_csv_file_that_excel_saved_in_the_windows_code_page_is_read_too()
    {
        var sheet = Read([.. "StudentName\nJos"u8, 0xE9, (byte)'\n'], UploadFileKind.Csv);

        Assert.Equal("José", Assert.Single(sheet.Rows).Cells[0]);
    }

    [Fact]
    public void A_csv_file_that_excel_saved_with_semicolons_is_read_too()
    {
        var sheet = Read("GPA;StudentName\r\n4.83;Nusrat Jahan\r\n"u8.ToArray(), UploadFileKind.Csv);

        Assert.Equal(["4.83", "Nusrat Jahan"], Assert.Single(sheet.Rows).Cells);
    }

    [Fact]
    public void Blank_rows_are_left_out_and_the_next_row_keeps_its_number()
    {
        var csv = Read("RollNo\n1\n\n,\n4\n\n"u8.ToArray(), UploadFileKind.Csv);
        var xlsx = Read(Workbook(book =>
        {
            var sheet = book.AddWorksheet("Students");
            sheet.Cell("A1").Value = "RollNo";
            sheet.Cell("A2").Value = "1";
            sheet.Cell("A5").Value = "4";
        }), UploadFileKind.Xlsx);

        Assert.Equal([2, 5], csv.Rows.Select(row => row.RowNumber));
        Assert.Equal([2, 5], xlsx.Rows.Select(row => row.RowNumber));
    }

    [Fact]
    public void Only_the_first_sheet_of_a_workbook_is_read()
    {
        var sheet = Read(Workbook(book =>
        {
            book.AddWorksheet("Certificates").Cell("A1").Value = "RollNo";
            var example = book.AddWorksheet("Example");
            example.Cell("A1").Value = "RollNo";
            example.Cell("A2").Value = "104520";
        }), UploadFileKind.Xlsx);

        Assert.Equal(["RollNo"], sheet.Headings);
        Assert.Empty(sheet.Rows);
    }

    [Fact]
    public void Numbers_and_dates_of_a_workbook_become_the_text_that_excel_shows()
    {
        var sheet = Read(Workbook(book =>
        {
            var students = book.AddWorksheet("Students");
            students.Cell("A1").Value = "RollNo";
            students.Cell("B1").Value = "GPA";
            students.Cell("C1").Value = "DateOfBirth";
            students.Cell("D1").Value = "ExamYear";
            students.Cell("E1").Value = "RegistrationNo";
            students.Cell("A2").Value = 104520;
            students.Cell("B2").Value = 4.83;
            students.Cell("C2").Value = new DateTime(2010, 5, 14);
            students.Cell("D2").Value = 2026;
            students.Cell("E2").Value = 0.1 + 0.2;
        }), UploadFileKind.Xlsx);

        Assert.Equal(["104520", "4.83", "2010-05-14", "2026", "0.3"], Assert.Single(sheet.Rows).Cells);
    }

    [Fact]
    public void Every_row_has_one_cell_for_each_heading()
    {
        var sheet = Read("A,B,C\n1\n1,2,3,4\n"u8.ToArray(), UploadFileKind.Csv);

        Assert.All(sheet.Rows, row => Assert.Equal(3, row.Cells.Count));
        Assert.Equal(["1", "", ""], sheet.Rows[0].Cells);
    }

    [Fact]
    public void An_empty_file_has_no_headings()
    {
        Assert.Empty(Read([], UploadFileKind.Csv).Headings);
        Assert.Empty(Read(Workbook(book => book.AddWorksheet("Students")), UploadFileKind.Xlsx).Headings);
    }

    [Theory]
    [InlineData(UploadFileKind.Csv)]
    [InlineData(UploadFileKind.Xlsx)]
    public void Reading_stops_at_one_row_more_than_allowed(UploadFileKind kind)
    {
        var rows = Enumerable.Range(1, 4).Select(i => $"{i}").ToList();
        var content = kind == UploadFileKind.Csv
            ? Encoding.UTF8.GetBytes(string.Join('\n', ["RollNo", .. rows]))
            : Workbook(book =>
            {
                var sheet = book.AddWorksheet("Students");
                sheet.Cell("A1").Value = "RollNo";
                for (var i = 0; i < rows.Count; i++)
                {
                    sheet.Cell(i + 2, 1).Value = rows[i];
                }
            });

        Assert.Equal(SheetProblem.TooManyRows, _reader.Read(new MemoryStream(content), kind, maxRows: 3).Problem);
        Assert.Equal(4, _reader.Read(new MemoryStream(content), kind, maxRows: 4).Sheet!.Rows.Count);
    }

    [Fact]
    public void A_file_that_is_not_a_workbook_cannot_be_read_as_one()
    {
        var notAZip = "RollNo\n1\n"u8.ToArray();
        var brokenZip = new byte[] { 0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4, 5, 6 };
        var zipWithoutAWorkbook = Zip(("readme.txt", "hello"u8.ToArray()));

        foreach (var content in new[] { notAZip, brokenZip, zipWithoutAWorkbook })
        {
            Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10).Problem);
        }
    }

    /// <summary>The host has 256 MB of memory, and the reader keeps the shared strings of a workbook as .NET text (2 bytes a letter).</summary>
    [Fact]
    public void A_workbook_that_would_unpack_to_far_more_than_a_real_upload_is_refused_before_reading()
    {
        const int Part = (int)WorkbookParts.MaxPartBytes;
        var bombs = new[]
        {
            Zip(("xl/sharedStrings.xml", new byte[WorkbookParts.MaxSharedStringsBytes + 1])),
            Zip(("xl/worksheets/sheet1.xml", new byte[Part + 1])),
            Zip(("xl/worksheets/sheet1.xml", new byte[Part]), ("xl/worksheets/sheet2.xml", new byte[WorkbookParts.MaxUnpackedBytes - Part + 1])),
            Zip([.. Enumerable.Range(0, WorkbookParts.MaxParts + 1).Select(i => ($"part{i}.xml", "a"u8.ToArray()))]),
        };

        Assert.All(bombs, bomb => Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(bomb), UploadFileKind.Xlsx, 10).Problem));
    }

    /// <summary>The limits above must leave room for a real upload of 10,000 rows with a different name in every cell.</summary>
    [Fact]
    public void A_full_workbook_of_10000_rows_is_well_within_the_limits()
    {
        var content = Workbook(book =>
        {
            var sheet = book.AddWorksheet("Students");
            var headings = UploadColumns.All.Select(column => column.Name).ToArray();
            for (var c = 0; c < headings.Length; c++)
            {
                sheet.Cell(1, c + 1).Value = headings[c];
            }

            for (var r = 2; r <= 10_001; r++)
            {
                sheet.Cell(r, 1).Value = "SSC";
                sheet.Cell(r, 2).Value = 2026;
                sheet.Cell(r, 3).Value = "100001";
                sheet.Cell(r, 4).Value = (100000 + r).ToString(System.Globalization.CultureInfo.InvariantCulture);
                sheet.Cell(r, 5).Value = (2122000000L + r).ToString(System.Globalization.CultureInfo.InvariantCulture);
                sheet.Cell(r, 6).Value = "Science";
                sheet.Cell(r, 7).Value = 4.83;
                sheet.Cell(r, 8).Value = $"Student Full Name Number {r:D6}";
                sheet.Cell(r, 9).Value = $"Father Full Name Number {r:D6}";
                sheet.Cell(r, 10).Value = $"Mother Full Name Number {r:D6}";
                sheet.Cell(r, 11).Value = new DateTime(2010, 5, 14, 0, 0, 0, DateTimeKind.Unspecified);
            }
        });
        using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);

        Assert.True(zip.Entries.Sum(entry => entry.Length) < WorkbookParts.MaxUnpackedBytes / 2);
        Assert.All(zip.Entries, entry => Assert.True(entry.Length < WorkbookParts.MaxPartBytes / 2, entry.FullName));
        Assert.True(zip.GetEntry("xl/sharedStrings.xml")!.Length < WorkbookParts.MaxSharedStringsBytes / 2);
        Assert.Equal(10_000, Read(content, UploadFileKind.Xlsx, maxRows: 10_000).Rows.Count);
    }

    [Fact]
    public void A_workbook_that_the_reader_cannot_follow_is_unreadable_whatever_goes_wrong_inside()
    {
        // From the review of US-12: a cell reference far outside a sheet made ExcelDataReader throw an OverflowException.
        var content = ChangePart(
            Workbook(book => book.AddWorksheet("Students").Cell("A2").Value = "1"),
            "xl/worksheets/sheet1.xml",
            xml => xml.Replace("r=\"A2\"", "r=\"ZZZZZZZZZ2\"", StringComparison.Ordinal));

        Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10).Problem);
    }

    [Fact]
    public void A_sheet_wider_than_any_upload_needs_is_refused()
    {
        var headings = string.Join(',', Enumerable.Range(1, SheetLimits.MaxColumns + 1).Select(i => $"C{i}"));
        var csv = Encoding.UTF8.GetBytes($"{headings}\n1\n");
        var xlsx = Workbook(book => book.AddWorksheet("Students").Cell("XFD1").Value = "Far right");

        Assert.Equal(SheetProblem.TooManyColumns, _reader.Read(new MemoryStream(csv), UploadFileKind.Csv, 10).Problem);
        Assert.Equal(SheetProblem.TooManyColumns, _reader.Read(new MemoryStream(xlsx), UploadFileKind.Xlsx, 10).Problem);
        Assert.Equal(SheetLimits.MaxColumns, Read(Encoding.UTF8.GetBytes($"{headings[..headings.LastIndexOf(',')]}\n1\n"), UploadFileKind.Csv).Headings.Count);
    }

    [Fact]
    public void A_cell_longer_than_any_field_is_refused_with_its_row()
    {
        var longCell = new string('a', SheetLimits.MaxCellLength + 1);
        var inRow3 = _reader.Read(new MemoryStream(Encoding.UTF8.GetBytes($"StudentName\nok\n{longCell}\n")), UploadFileKind.Csv, 10);
        var inHeadings = _reader.Read(new MemoryStream(Encoding.UTF8.GetBytes($"{longCell}\nok\n")), UploadFileKind.Csv, 10);

        Assert.Equal((SheetProblem.CellTooLong, 3), (inRow3.Problem, inRow3.RowNumber));
        Assert.Equal((SheetProblem.CellTooLong, 1), (inHeadings.Problem, inHeadings.RowNumber));
        Assert.Equal(SheetLimits.MaxCellLength, Read(Encoding.UTF8.GetBytes($"StudentName\n{longCell[1..]}\n"), UploadFileKind.Csv).Rows[0].Cells[0].Length);
    }

    /// <summary>Blank rows cost little each, but a file of nothing but line breaks has millions of them.</summary>
    [Fact]
    public void A_file_of_mostly_blank_rows_is_refused()
    {
        const int MaxRows = 3;
        var blank = Encoding.UTF8.GetBytes("RollNo\n1\n" + new string('\n', MaxRows * SheetLimits.RowsReadPerAllowedRow) + "2\n");
        var fewBlank = Encoding.UTF8.GetBytes("RollNo\n1\n" + new string('\n', 20) + "2\n");

        Assert.Equal(SheetProblem.TooManyBlankRows, _reader.Read(new MemoryStream(blank), UploadFileKind.Csv, MaxRows).Problem);
        Assert.Equal(2, Read(fewBlank, UploadFileKind.Csv, MaxRows).Rows.Count);
    }

    /// <summary>
    /// From the second review of US-12: ExcelDataReader builds a whole cell, row or file of rows before the reader can
    /// measure it. One quoted cell of 10 MB cost it 450 MB, more than the host has. These are refused before that.
    /// </summary>
    [Fact]
    public void A_csv_file_past_a_limit_is_refused_before_excel_data_reader_builds_it()
    {
        var longCell = Encoding.UTF8.GetBytes("StudentName,GPA\nok,5\n\"" + new string('x', 10_000_000) + "\",4\n");
        var wide = Encoding.UTF8.GetBytes(new string(',', 1_000_000) + "x\n1\n");
        var blank = Encoding.UTF8.GetBytes("RollNo\n1\n" + new string('\n', 10_000_000));

        var (inRow3, longCellBytes) = Measured(() => _reader.Read(new MemoryStream(longCell), UploadFileKind.Csv, 10_000));
        var (tooWide, wideBytes) = Measured(() => _reader.Read(new MemoryStream(wide), UploadFileKind.Csv, 10_000));
        var (tooBlank, blankBytes) = Measured(() => _reader.Read(new MemoryStream(blank), UploadFileKind.Csv, 10_000));

        Assert.Equal((SheetProblem.CellTooLong, 3), (inRow3.Problem, inRow3.RowNumber));
        Assert.Equal(SheetProblem.TooManyColumns, tooWide.Problem);
        Assert.Equal(SheetProblem.TooManyBlankRows, tooBlank.Problem);
        Assert.All([longCellBytes, wideBytes, blankBytes], bytes => Assert.True(bytes < SmallAllocation, $"{bytes:N0} bytes"));
    }

    /// <summary>
    /// The check before reading must split a file exactly as ExcelDataReader 3.9 does, or it would refuse a real file
    /// or let a long cell through. These are its rules, found by trying them.
    /// </summary>
    [Fact]
    public void Quotes_line_breaks_and_separators_are_read_as_excel_writes_them()
    {
        var filler = string.Concat(Enumerable.Range(7, 2000).Select(i => $"{i},Name {i}\n"));
        var csv = "RollNo,StudentName\n1, \"Rahim, Karim\"\n2,O\"Brien\n3,\"Said \"\"Sami\"\"\"\n4,\"Line\nbreak\"\n5,\"Kabir\" Khan\n" + filler;

        var rows = Read(Encoding.UTF8.GetBytes(csv), UploadFileKind.Csv, maxRows: 3000).Rows;
        var oldMac = Read(Encoding.UTF8.GetBytes("RollNo\r1\r2\r"), UploadFileKind.Csv).Rows;
        var semicolons = Read(Encoding.UTF8.GetBytes("RollNo;StudentName\n1;Rahim, Karim\n"), UploadFileKind.Csv).Rows;

        SheetRow[] first = [new(2, ["1", "Rahim, Karim"]), new(3, ["2", "O\"Brien"]), new(4, ["3", "Said \"Sami\""]), new(5, ["4", "Line\nbreak"]), new(6, ["5", "Kabir Khan"])];
        Assert.Equal(first, rows.Take(5), RowComparer.Instance);
        Assert.Equal((2005, 2006), (rows.Count, rows[^1].RowNumber));
        Assert.Equal(["1", "2"], oldMac.Select(row => row.Cells[0]));
        Assert.Equal(["1", "Rahim, Karim"], semicolons[0].Cells);
    }

    /// <summary>From the second review of US-12: ExcelDataReader builds every text and attribute whole; one text of 15 million letters cost it 167 MB.</summary>
    [Theory]
    [InlineData("text")]
    [InlineData("attribute")]
    public void A_workbook_text_or_tag_far_longer_than_any_cell_is_refused_before_it_is_read(string where)
    {
        var huge = new string('a', 15_000_000);
        var content = ChangePart(
            Workbook(book =>
            {
                var sheet = book.AddWorksheet("Students");
                sheet.Cell("A1").Value = "StudentName";
                sheet.Cell("A2").Value = "Rahim";
                sheet.Cell("A2").ShareString = false;
            }),
            "xl/worksheets/sheet1.xml",
            xml => where == "text"
                ? xml.Replace(">Rahim<", $">{huge}<", StringComparison.Ordinal)
                : xml.Replace("r=\"A2\"", $"r=\"A2\" note=\"{huge}\"", StringComparison.Ordinal));

        var (result, allocated) = Measured(() => _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10));

        Assert.Equal((SheetProblem.CellTooLong, 0), (result.Problem, result.RowNumber));
        Assert.True(allocated < SmallAllocation, $"{allocated:N0} bytes");
    }

    /// <summary>A &lt; inside a comment or a CDATA section does not end it, so it cannot hide a long text from the check.</summary>
    [Theory]
    [InlineData("comment")]
    [InlineData("cdata")]
    public void A_long_comment_or_cdata_section_is_refused_even_with_brackets_inside(string where)
    {
        var inside = string.Concat(Enumerable.Repeat("x<y ", 20_000));
        var content = ChangePart(
            Workbook(book =>
            {
                var sheet = book.AddWorksheet("Students");
                sheet.Cell("A1").Value = "StudentName";
                sheet.Cell("A2").Value = "Rahim";
                sheet.Cell("A2").ShareString = false;
            }),
            "xl/worksheets/sheet1.xml",
            xml => where == "comment"
                ? xml.Insert(xml.IndexOf("?>", StringComparison.Ordinal) + 2, $"<!--{inside}-->")
                : xml.Replace(">Rahim<", $"><![CDATA[{inside}]]><", StringComparison.Ordinal));

        Assert.Equal(SheetProblem.CellTooLong, _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10).Problem);
    }

    /// <summary>In ISO-2022-JP the byte of &lt; can stand inside a Japanese letter, so only UTF-8 is taken.</summary>
    [Fact]
    public void A_workbook_part_that_names_another_encoding_is_refused()
    {
        var workbook = Workbook(book => book.AddWorksheet("Students").Cell("A1").Value = "StudentName");
        var content = ChangePart(workbook, "xl/worksheets/sheet1.xml", xml => xml.Replace("utf-8", "iso-2022-jp", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10).Problem);
    }

    /// <summary>Excel writes the parts of a workbook in UTF-8; the check before reading counts bytes, so it refuses any other.</summary>
    [Fact]
    public void A_workbook_part_written_in_utf16_is_refused()
    {
        var workbook = Workbook(book => book.AddWorksheet("Students").Cell("A1").Value = "StudentName");
        var content = ChangePart(workbook, "xl/worksheets/sheet1.xml", xml => xml.Replace("utf-8", "utf-16", StringComparison.OrdinalIgnoreCase), Encoding.Unicode);

        Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(content), UploadFileKind.Xlsx, 10).Problem);
    }

    [Fact]
    public void The_test_files_of_the_repository_have_the_columns_of_the_template()
    {
        var valid = Read(File.ReadAllBytes(TestFile("valid_500.xlsx")), UploadFileKind.Xlsx, maxRows: 1000);
        var large = Read(File.ReadAllBytes(TestFile("large_10000.csv")), UploadFileKind.Csv, maxRows: 10_000);

        Assert.Equal(UploadColumns.All.Select(column => column.Name), valid.Headings);
        Assert.Equal(500, valid.Rows.Count);
        Assert.Equal(10_000, large.Rows.Count);
        Assert.Equal(10_001, large.Rows[^1].RowNumber);
    }

    private static byte[] ChangePart(byte[] workbook, string part, Func<string, string> change, Encoding? encoding = null)
    {
        using var stream = new MemoryStream();
        stream.Write(workbook);
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry(part)!;
            string xml;
            using (var reader = new StreamReader(entry.Open()))
            {
                xml = reader.ReadToEnd();
            }

            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(part).Open(), encoding ?? new UTF8Encoding(false));
            writer.Write(change(xml));
        }

        return stream.ToArray();
    }

    private static byte[] Zip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var entry = zip.CreateEntry(name, CompressionLevel.SmallestSize).Open();
                entry.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class RowComparer : IEqualityComparer<SheetRow>
    {
        public static RowComparer Instance { get; } = new();

        public bool Equals(SheetRow? x, SheetRow? y) => x?.RowNumber == y?.RowNumber && x!.Cells.SequenceEqual(y!.Cells);

        public int GetHashCode(SheetRow obj) => obj.RowNumber;
    }
}
