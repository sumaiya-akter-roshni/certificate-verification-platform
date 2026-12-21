using System.IO.Compression;
using System.Net;
using System.Xml.Linq;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Users;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>US-11: an Issuer downloads the Excel template for a bulk upload.</summary>
public class UploadTemplateTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Template = "/api/v1/bulk-uploads/template";

    /// <summary>The columns of an upload, in this order. A change here breaks the files people already filled in.</summary>
    private static readonly string[] Columns =
        ["ExamType", "ExamYear", "EIIN", "RollNo", "RegistrationNo", "StudentGroup", "GPA", "StudentName", "FatherName", "MotherName", "DateOfBirth"];

    [Fact]
    public async Task An_Issuer_gets_an_empty_sheet_with_one_column_for_each_field()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await issuer.GetAsync(Template);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("certificate-upload-template.xlsx", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName);
        var sheets = Workbook.Read(await response.Content.ReadAsByteArrayAsync());
        var (name, rows) = sheets[0];
        Assert.Equal("Certificates", name);
        // Only the headings: an example row would be uploaded as a real certificate if nobody deleted it.
        Assert.Equal(Columns, Assert.Single(rows));
    }

    [Fact]
    public async Task An_example_sheet_shows_one_filled_in_row()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var sheets = Workbook.Read(await issuer.GetByteArrayAsync(Template));

        // On its own sheet, because an upload reads only the first sheet: the example is never uploaded by mistake.
        var (_, rows) = Assert.Single(sheets, sheet => sheet.Name == "Example");
        Assert.Equal(2, rows.Count);
        Assert.Equal(Columns, rows[0]);
        Assert.Equal(Columns.Length, rows[1].Length);
        Assert.All(rows[1], cell => Assert.NotEmpty(cell));
    }

    [Fact]
    public async Task A_help_sheet_says_what_to_enter_in_every_column()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var file = await issuer.GetByteArrayAsync(Template);

        var sheets = Workbook.Read(file);
        Assert.Equal(["Certificates", "Example", "Help"], sheets.Select(sheet => sheet.Name));
        var rows = sheets[2].Rows;
        Assert.Equal(["Column", "What to enter"], rows[0]);
        Assert.Equal(Columns, rows.Skip(1).Select(row => row[0]));
        Assert.All(rows.Skip(1), row => Assert.True(row.Length == 2 && row.All(cell => cell.Length > 0), $"Row {string.Join(" | ", row)} is not filled in."));

        // The long rules wrap inside their column instead of running out of it.
        using var zip = new ZipArchive(new MemoryStream(file));
        var formats = Workbook.Load(zip, "xl/styles.xml").Descendants(Workbook.Main + "cellXfs").Single().Elements(Workbook.Main + "xf").ToList();
        var rules = Workbook.Load(zip, "xl/worksheets/sheet3.xml").Descendants(Workbook.Main + "col").Single(col => (int)col.Attribute("min")! == 2);
        Assert.Equal("1", (string?)formats[(int?)rules.Attribute("style") ?? 0].Element(Workbook.Main + "alignment")?.Attribute("wrapText"));
    }

    [Fact]
    public async Task The_file_is_a_complete_workbook_that_excel_opens_without_repairs()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        using var zip = new ZipArchive(new MemoryStream(await issuer.GetByteArrayAsync(Template)));

        var paths = zip.Entries.Select(entry => entry.FullName).ToHashSet();
        XNamespace types = "http://schemas.openxmlformats.org/package/2006/content-types";
        Assert.All(Workbook.Load(zip, "[Content_Types].xml").Descendants(types + "Override"),
            part => Assert.Contains(((string)part.Attribute("PartName")!).TrimStart('/'), paths));
        Assert.All(Workbook.Targets(zip, "_rels/.rels", folder: "").Concat(Workbook.Targets(zip, "xl/_rels/workbook.xml.rels", folder: "xl/")),
            target => Assert.Contains(target, paths));

        var formats = Workbook.Load(zip, "xl/styles.xml").Descendants(Workbook.Main + "cellXfs").Single().Elements(Workbook.Main + "xf").Count();
        foreach (var sheet in paths.Where(path => path.StartsWith("xl/worksheets/", StringComparison.Ordinal)))
        {
            var xml = Workbook.Load(zip, sheet);
            var styles = xml.Descendants(Workbook.Main + "c").Select(cell => (int?)cell.Attribute("s"))
                .Concat(xml.Descendants(Workbook.Main + "col").Select(col => (int?)col.Attribute("style")));
            Assert.All(styles.OfType<int>(), style => Assert.InRange(style, 0, formats - 1));
            var pane = Assert.Single(xml.Descendants(Workbook.Main + "pane"));
            Assert.Equal(("1", "frozen"), ((string?)pane.Attribute("ySplit"), (string?)pane.Attribute("state")));
        }
    }

    [Fact]
    public async Task Ids_and_dates_are_text_cells_and_the_example_year_and_gpa_are_numbers()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        using var zip = new ZipArchive(new MemoryStream(await issuer.GetByteArrayAsync(Template)));

        var formats = Workbook.Load(zip, "xl/styles.xml").Descendants(Workbook.Main + "cellXfs").Single().Elements(Workbook.Main + "xf")
            .Select(xf => (string?)xf.Attribute("numFmtId")).ToList();
        var columns = Workbook.Load(zip, "xl/worksheets/sheet1.xml").Descendants(Workbook.Main + "col")
            .ToDictionary(col => Columns[(int)col.Attribute("min")! - 1], col => formats[(int?)col.Attribute("style") ?? 0]);
        Assert.Equal(["EIIN", "RollNo", "RegistrationNo", "DateOfBirth"], columns.Where(column => column.Value == "49").Select(column => column.Key));

        var example = Workbook.Load(zip, "xl/worksheets/sheet2.xml").Descendants(Workbook.Main + "row").ElementAt(1).Elements(Workbook.Main + "c").ToList();
        foreach (var number in new[] { "ExamYear", "GPA" })
        {
            var cell = example[Array.IndexOf(Columns, number)];
            Assert.Null(cell.Attribute("t"));
            Assert.True(decimal.TryParse((string?)cell.Element(Workbook.Main + "v"), System.Globalization.CultureInfo.InvariantCulture, out _), number);
        }
        Assert.Equal("inlineStr", (string?)example[Array.IndexOf(Columns, "RollNo")].Attribute("t"));
    }

    [Fact]
    public async Task Without_a_login_the_template_is_refused()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateHttpsClient().GetAsync(Template)).StatusCode);
    }

    [Fact]
    public async Task A_Super_Admin_may_download_it_too()
    {
        var (superAdmin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        Assert.Equal(HttpStatusCode.OK, (await superAdmin.GetAsync(Template)).StatusCode);
    }

    [Theory]
    [InlineData(StaffRoles.Approver)]
    [InlineData(StaffRoles.Auditor)]
    public async Task Other_roles_may_not_download_it(string role)
    {
        var (other, _) = await api.SignedInAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Template)).StatusCode);
    }

    /// <summary>Reads the cells of a small .xlsx with the zip and XML classes of .NET, so the test does not trust an Excel library.</summary>
    private static class Workbook
    {
        public static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRelations = "http://schemas.openxmlformats.org/package/2006/relationships";

        public static List<(string Name, List<string[]> Rows)> Read(byte[] file)
        {
            using var zip = new ZipArchive(new MemoryStream(file));
            var targets = Load(zip, "xl/_rels/workbook.xml.rels").Root!.Elements(PackageRelations + "Relationship")
                .ToDictionary(relation => (string)relation.Attribute("Id")!, relation => "xl/" + ((string)relation.Attribute("Target")!).TrimStart('/').Replace("xl/", ""));
            var shared = zip.GetEntry("xl/sharedStrings.xml") is null
                ? []
                : Load(zip, "xl/sharedStrings.xml").Root!.Elements(Main + "si").Select(item => string.Concat(item.Descendants(Main + "t").Select(text => text.Value))).ToList();

            return Load(zip, "xl/workbook.xml").Descendants(Main + "sheet")
                .Select(sheet => ((string)sheet.Attribute("name")!, Rows(Load(zip, targets[(string)sheet.Attribute(Relations + "id")!]), shared)))
                .ToList();
        }

        private static List<string[]> Rows(XDocument sheet, List<string> shared) =>
            sheet.Descendants(Main + "row")
                .Select(row => row.Elements(Main + "c").Select(cell => (string?)cell.Attribute("t") switch
                {
                    "inlineStr" => string.Concat(cell.Descendants(Main + "t").Select(text => text.Value)),
                    "s" => shared[(int)cell.Element(Main + "v")!],
                    _ => (string?)cell.Element(Main + "v") ?? "",
                }).ToArray())
                .ToList();

        /// <summary>The parts a relationships file points to, as paths inside the zip.</summary>
        public static IEnumerable<string> Targets(ZipArchive zip, string relationships, string folder) =>
            Load(zip, relationships).Root!.Elements(PackageRelations + "Relationship").Select(relation => folder + (string)relation.Attribute("Target")!);

        public static XDocument Load(ZipArchive zip, string path)
        {
            using var stream = zip.GetEntry(path)?.Open() ?? throw new InvalidOperationException($"{path} is missing.");
            return XDocument.Load(stream);
        }
    }
}
