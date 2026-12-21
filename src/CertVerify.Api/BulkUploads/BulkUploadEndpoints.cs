
using System.IO.Compression;
using System.Security;
using System.Text;
using CertVerify.Api.Setup;
using CertVerify.Domain.Users;

namespace CertVerify.Api.BulkUploads;

internal static class BulkUploadEndpoints
{
    public static IEndpointRouteBuilder MapBulkUploadEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/bulk-uploads")
            .WithTags("Bulk uploads")
            .RequireAuthorization();

        group.MapGet("/template", DownloadTemplate)
            .RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Download Excel certificate upload template");

        return app;
    }

    private static IResult DownloadTemplate()
    {
        var headers = new[]
        {
            "ExamType", "ExamYear", "EIIN", "RollNo",
            "RegistrationNo", "StudentGroup", "GPA",
            "StudentName", "FatherName", "MotherName", "DateOfBirth"
        };

        var example = new[]
        {
            "SSC", "2025", "123456", "10001",
            "2025123456", "Science", "4.50",
            "Example Student", "Example Father",
            "Example Mother", "2008-05-15"
        };

        using var memory = new MemoryStream();

        using (var archive = new ZipArchive(
            memory, ZipArchiveMode.Create, true))
        {
            AddFile(archive, "[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);

            AddFile(archive, "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);

            AddFile(archive, "xl/workbook.xml",
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                          xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets>
                    <sheet name="Certificate Upload" sheetId="1" r:id="rId1"/>
                  </sheets>
                </workbook>
                """);

            AddFile(archive, "xl/_rels/workbook.xml.rels",
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            var sheet = new StringBuilder();

            sheet.Append("""
                <?xml version="1.0" encoding="UTF-8"?>
                <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <sheetData>
                """);

            AppendRow(sheet, 1, headers);
            AppendRow(sheet, 2, example);

            sheet.Append("""
                  </sheetData>
                </worksheet>
                """);

            AddFile(archive, "xl/worksheets/sheet1.xml", sheet.ToString());
        }

        return Results.File(
            memory.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "certificate-upload-template.xlsx");
    }

    private static void AppendRow(
        StringBuilder sheet, int rowNumber, string[] values)
    {
        sheet.Append($"<row r=\"{rowNumber}\">");

        for (var i = 0; i < values.Length; i++)
        {
            var column = GetColumnName(i + 1);
            var value = SecurityElement.Escape(values[i]) ?? "";

            sheet.Append(
                $"<c r=\"{column}{rowNumber}\" t=\"inlineStr\"><is><t>{value}</t></is></c>");
        }

        sheet.Append("</row>");
    }

    private static string GetColumnName(int column)
    {
        var name = "";

        while (column > 0)
        {
            column--;
            name = (char)('A' + column % 26) + name;
            column /= 26;
        }

        return name;
    }

    private static void AddFile(
        ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);

        using var stream = entry.Open();
        using var writer = new StreamWriter(
            stream, new UTF8Encoding(false));

        writer.Write(content);
    }
}
