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

        var sheets = Workbook.Read(await issuer.GetByteArrayAsync(Template));

        Assert.Equal(["Certificates", "Example", "Help"], sheets.Select(sheet => sheet.Name));
        var rows = sheets[2].Rows;
        Assert.Equal(["Column", "What to enter"], rows[0]);
        Assert.Equal(Columns, rows.Skip(1).Select(row => row[0]));
        Assert.All(rows.Skip(1), row => Assert.True(row.Length == 2 && row.All(cell => cell.Length > 0), $"Row {string.Join(" | ", row)} is not filled in."));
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
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateHttpsClient().GetAsync(Template)).StatusCode);
    }

    /// <summary>Reads the cells of a small .xlsx with the zip and XML classes of .NET, so the test does not trust an Excel library.</summary>
    private static class Workbook
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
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

        private static XDocument Load(ZipArchive zip, string path)
        {
            using var stream = zip.GetEntry(path)?.Open() ?? throw new InvalidOperationException($"{path} is missing.");
            return XDocument.Load(stream);
        }
    }
}
