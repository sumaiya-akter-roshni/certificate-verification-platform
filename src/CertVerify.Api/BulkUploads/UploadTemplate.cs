using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using CertVerify.Application.BulkUploads;

namespace CertVerify.Api.BulkUploads;

/// <summary>
/// The Excel template of a bulk upload (US-11). Sheet 1 has only the headings: an upload reads only the first sheet,
/// so the filled-in row of sheet 2 (Example) is never uploaded by mistake. Sheet 3 (Help) says what to enter.
/// Written with the zip and XML classes of .NET, so the API needs no Excel library for it.
/// </summary>
internal static class UploadTemplate
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string FileName = "certificate-upload-template.xlsx";

    // Cell formats in styles.xml: 0 normal, 1 bold heading, 2 text ("@"), so Excel keeps a value as typed, 3 wrapped text.
    private const int Bold = 1;
    private const int Text = 2;
    private const int Wrap = 3;

    /// <summary>The file. It never changes while the API runs, so it is made once.</summary>
    public static byte[] File { get; } = Create();

    private static byte[] Create()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/worksheets/sheet2.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/worksheets/sheet3.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                </Types>
                """);
            Add(zip, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            Add(zip, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets>
                    <sheet name="Certificates" sheetId="1" r:id="rId1"/>
                    <sheet name="Example" sheetId="2" r:id="rId2"/>
                    <sheet name="Help" sheetId="3" r:id="rId3"/>
                  </sheets>
                </workbook>
                """);
            Add(zip, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet2.xml"/>
                  <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet3.xml"/>
                  <Relationship Id="rId4" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                </Relationships>
                """);
            Add(zip, "xl/styles.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
                  <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
                  <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
                  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
                  <cellXfs count="4">
                    <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                    <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/>
                    <xf numFmtId="49" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
                    <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf>
                  </cellXfs>
                  <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
                </styleSheet>
                """);

            var columns = UploadColumns.All;
            int[] widths = [.. columns.Select(column => Math.Max(column.Name.Length, column.Example.Length) + 4)];
            int[] formats = [.. columns.Select(column => column.IsText ? Text : 0)];
            string[] headings = [.. columns.Select(column => column.Name)];
            Add(zip, "xl/worksheets/sheet1.xml", Sheet(widths, formats, [headings]));
            Add(zip, "xl/worksheets/sheet2.xml", Sheet(widths, formats, [headings, [.. columns.Select(column => column.Example)]]));
            Add(zip, "xl/worksheets/sheet3.xml", Sheet(
                [16, 90],
                [0, Wrap],
                [["Column", "What to enter"], .. columns.Select(column => new[] { column.Name, column.Rule })]));
        }
        return memory.ToArray();
    }

    /// <summary>
    /// A sheet whose first row is a bold heading that stays in view. <paramref name="formats"/>: one per column, for
    /// its empty cells and its filled ones. A value that reads as a number, in a column that is not text, is a number.
    /// </summary>
    private static string Sheet(int[] widths, int[] formats, IReadOnlyList<string[]> rows)
    {
        var sheet = new StringBuilder("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>
            <cols>
            """);
        for (var column = 0; column < widths.Length; column++)
        {
            sheet.Append($"""<col min="{column + 1}" max="{column + 1}" width="{widths[column]}" customWidth="1" style="{formats[column]}"/>""");
        }
        sheet.Append("</cols><sheetData>");
        for (var row = 0; row < rows.Count; row++)
        {
            sheet.Append($"""<row r="{row + 1}">""");
            for (var column = 0; column < rows[row].Length; column++)
            {
                var value = rows[row][column];
                var format = row == 0 ? Bold : formats[column];
                var reference = $"{ColumnName(column + 1)}{row + 1}";
                var style = format == 0 ? "" : $" s=\"{format}\"";
                sheet.Append(row > 0 && format != Text && decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _)
                    ? $"""<c r="{reference}"{style}><v>{value}</v></c>"""
                    : $"""<c r="{reference}"{style} t="inlineStr"><is><t>{SecurityElement.Escape(value)}</t></is></c>""");
            }
            sheet.Append("</row>");
        }
        return sheet.Append("</sheetData></worksheet>").ToString();
    }

    /// <summary>1 is A, 26 is Z, 27 is AA.</summary>
    private static string ColumnName(int column)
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

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }
}
