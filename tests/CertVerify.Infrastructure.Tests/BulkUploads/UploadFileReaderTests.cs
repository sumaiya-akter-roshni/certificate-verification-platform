using System.IO.Compression;
using System.Text;
using CertVerify.Application.BulkUploads;
using CertVerify.Infrastructure.BulkUploads;
using ClosedXML.Excel;

namespace CertVerify.Infrastructure.Tests.BulkUploads;

/// <summary>FR-BULK-02: the first sheet of an .xlsx file or a .csv file becomes headings and rows of text.</summary>
public class UploadFileReaderTests
{
    private readonly UploadFileReader _reader = new();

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

    [Fact]
    public void A_workbook_that_would_unpack_to_far_more_than_a_real_upload_is_refused_before_reading()
    {
        var bomb = Zip(("xl/sharedStrings.xml", new byte[UploadFileReader.MaxUnpackedBytes + 1]));

        Assert.Equal(SheetProblem.Unreadable, _reader.Read(new MemoryStream(bomb), UploadFileKind.Xlsx, 10).Problem);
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
