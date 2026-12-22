using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Domain.Users;
using CertVerify.Tests.Shared;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Api.IntegrationTests.BulkUploads;

/// <summary>US-12: an Issuer uploads an .xlsx or .csv file and sees which rows can become drafts, and why the others cannot.</summary>
public class UploadFileTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Uploads = "/api/v1/bulk-uploads";
    private const string Headings = "ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,GPA,StudentName,FatherName,MotherName,DateOfBirth";
    private const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private sealed record Summary(Guid Id, string FileName, string Status, int TotalRows, int ValidRows, int InvalidRows, int ImportedRows, DateTimeOffset UploadedAt, string? UploadedBy);

    private sealed record Mistake(int RowNumber, string Column, string Message);

    private sealed record Preview(
        int RowNumber, string Exam, string Eiin, string Institution, string RollNo, string RegistrationNo, string StudentGroup,
        decimal Gpa, string StudentName, string FatherName, string MotherName, DateOnly DateOfBirth);

    private sealed record Paged<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

    /// <summary>A body whose length is not known before it is sent, as when a client streams a file.</summary>
    private static byte[] ChangeSheet(byte[] workbook, Func<string, string> change)
    {
        using var stream = new MemoryStream();
        stream.Write(workbook);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!;
            string xml;
            using (var reader = new StreamReader(sheet.Open()))
            {
                xml = reader.ReadToEnd();
            }

            sheet.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open(), new UTF8Encoding(false));
            writer.Write(change(xml));
        }

        return stream.ToArray();
    }

    private sealed class UnknownLength(byte[] content) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(content).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    /// <summary>A row for SSC 2026 at the first seeded institute; the roll is new unless one is given.</summary>
    private static string Row(string? rollNo = null, string gpa = "4.83", string name = "Nusrat Jahan") =>
        $"SSC,2026,100001,{rollNo ?? DraftData.NextRoll()},2122334455,Science,{gpa},{name},Abdul Karim,Salma Begum,2010-05-14";

    private static byte[] Csv(params string[] rows) => Encoding.UTF8.GetBytes(string.Join("\r\n", [Headings, .. rows]) + "\r\n");

    private static byte[] TestFile(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", name));

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string? fileName, byte[] content, string type = "text/csv")
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(type);
        return client.PostAsync(fileName is null ? Uploads : $"{Uploads}?fileName={Uri.EscapeDataString(fileName)}", body);
    }

    private static async Task<Summary> UploadedAsync(HttpClient client, string fileName, byte[] content, string type = "text/csv")
    {
        var response = await UploadAsync(client, fileName, content, type);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var summary = (await response.Content.ReadFromJsonAsync<Summary>())!;
        Assert.Equal($"{Uploads}/{summary.Id}", response.Headers.Location?.OriginalString);
        return summary;
    }

    private static async Task<string> FileProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("https://verify.example/errors/validation", problem.RootElement.GetProperty("type").GetString());
        return Assert.Single(problem.RootElement.GetProperty("errors").GetProperty("file").EnumerateArray()).GetString()!;
    }

    private static async Task<IReadOnlyList<Mistake>> MistakesAsync(HttpClient client, Guid id)
    {
        var mistakes = new List<Mistake>();
        for (var page = 1; ; page++)
        {
            var result = (await client.GetFromJsonAsync<Paged<Mistake>>($"{Uploads}/{id}/errors?page={page}&pageSize=100"))!;
            mistakes.AddRange(result.Items);
            if (mistakes.Count >= result.TotalCount)
            {
                return mistakes;
            }
        }
    }

    /// <summary>The exams and institutes that the files of tools/CertVerify.Tools.TestData name.</summary>
    private async Task AddExamsAndInstitutesOfTheTestFilesAsync()
    {
        await using var db = TestSqlServer.CreateContext(api.Database.Owner);
        var exams = await db.Exams.Select(e => new { e.Type, e.Year }).ToListAsync();
        foreach (var type in Enum.GetValues<ExamType>())
        {
            for (short year = 2015; year <= 2026; year++)
            {
                if (!exams.Exists(e => e.Type == type && e.Year == year))
                {
                    db.Exams.Add(new Exam { Id = Guid.NewGuid(), Type = type, Year = year, DisplayName = $"{type.ToString().ToUpperInvariant()} {year}" });
                }
            }
        }

        var eiins = await db.Institutions.Select(i => i.Eiin).ToListAsync();
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "testdata", "institutions.csv")).Skip(1))
        {
            var cells = line.Split(',');
            if (!eiins.Contains(cells[0]))
            {
                db.Institutions.Add(new Institution { Id = Guid.NewGuid(), Eiin = cells[0], Name = cells[1], District = cells[2] });
            }
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task An_Issuer_uploads_a_csv_file_and_sees_the_valid_rows_and_the_reason_for_each_wrong_one()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = DraftData.NextRoll();

        var summary = await UploadedAsync(issuer, "results.csv", Csv(Row(roll), Row(gpa: "5.50", name: ""), Row()));

        Assert.Equal(("results.csv", "Previewed", 3, 2, 1, 0), (summary.FileName, summary.Status, summary.TotalRows, summary.ValidRows, summary.InvalidRows, summary.ImportedRows));
        Assert.Equal("Test Staff", summary.UploadedBy);
        Assert.Equal(summary, await issuer.GetFromJsonAsync<Summary>($"{Uploads}/{summary.Id}"));
        Assert.Equal(
            [new Mistake(3, "GPA", "GPA must be between 0.00 and 5.00."), new Mistake(3, "StudentName", "Enter the student's name.")],
            await MistakesAsync(issuer, summary.Id));
        var rows = (await issuer.GetFromJsonAsync<Paged<Preview>>($"{Uploads}/{summary.Id}/rows"))!;
        Assert.Equal([2, 4], rows.Items.Select(row => row.RowNumber));
        Assert.Equal(
            new Preview(2, "SSC 2026", "100001", "Sample Govt. High School", roll, "2122334455", "Science", 4.83m, "Nusrat Jahan", "Abdul Karim", "Salma Begum", new DateOnly(2010, 5, 14)),
            rows.Items[0]);
    }

    [Fact]
    public async Task The_mistakes_found_in_the_test_workbook_are_the_ones_it_was_made_with()
    {
        await AddExamsAndInstitutesOfTheTestFilesAsync();
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var summary = await UploadedAsync(issuer, "errors_mixed.xlsx", TestFile("errors_mixed.xlsx"), XlsxType);

        var expected = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "testdata", "errors_expected.csv")).Skip(1)
            .Select(line => line.Split(','))
            .Select(cells => (int.Parse(cells[0], CultureInfo.InvariantCulture), cells[1]));
        Assert.Equal(expected.Order(), (await MistakesAsync(issuer, summary.Id)).Select(m => (m.RowNumber, m.Column)).Order());
        Assert.Equal((50, 0, 50), (summary.TotalRows, summary.ValidRows, summary.InvalidRows));
    }

    [Fact]
    public async Task Every_row_of_the_valid_test_workbook_and_of_the_file_of_ten_thousand_rows_can_become_a_draft()
    {
        await AddExamsAndInstitutesOfTheTestFilesAsync();
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var valid = await UploadedAsync(issuer, "valid_500.xlsx", TestFile("valid_500.xlsx"), XlsxType);
        var large = await UploadedAsync(issuer, "large_10000.csv", TestFile("large_10000.csv"));

        Assert.Equal((500, 500, 0), (valid.TotalRows, valid.ValidRows, valid.InvalidRows));
        Assert.Equal((10_000, 10_000, 0), (large.TotalRows, large.ValidRows, large.InvalidRows));
        Assert.Equal(10_000, await api.QueryAsync(db => db.BulkUploadRows.CountAsync(row => row.BulkUploadId == large.Id)));
    }

    [Fact]
    public async Task A_file_without_a_column_of_the_template_is_refused_and_names_the_column()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var uploads = await api.QueryAsync(db => db.BulkUploads.CountAsync());

        Assert.Equal("The file has no column GPA.", await FileProblemAsync(await UploadAsync(issuer, "missing_column.csv", TestFile("missing_column.csv"))));
        Assert.Equal(
            "The file has no columns GPA and DateOfBirth.",
            await FileProblemAsync(await UploadAsync(issuer, "a.csv", "ExamType,ExamYear,EIIN,RollNo,RegistrationNo,StudentGroup,StudentName,FatherName,MotherName\nSSC,2026,100001,1,2,Science,A,B,C\n"u8.ToArray())));
        Assert.Equal(uploads, await api.QueryAsync(db => db.BulkUploads.CountAsync()));
    }

    [Fact]
    public async Task Headings_are_found_in_any_order_and_case_and_other_columns_are_left_alone()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var content = $"""
            Notes,dateofbirth,MotherName,FatherName,StudentName,gpa,StudentGroup,RegistrationNo,RollNo,eiin,ExamYear,ExamType
            call back,2010-05-14,Salma Begum,Abdul Karim,Nusrat Jahan,4.83,Science,2122334455,{DraftData.NextRoll()},100001,2026,ssc
            """;

        var summary = await UploadedAsync(issuer, "reordered.CSV", Encoding.UTF8.GetBytes(content));

        Assert.Equal((1, 1), (summary.TotalRows, summary.ValidRows));
    }

    [Fact]
    public async Task A_roll_that_a_certificate_already_has_is_a_mistake_of_its_row()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var roll = DraftData.NextRoll();
        var draft = await issuer.PostAsJsonAsync("/api/v1/certificates", DraftData.Draft(rollNo: roll, examId: DraftData.Ssc2025));
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);

        var summary = await UploadedAsync(issuer, "again.csv", Csv(Row(), Row(roll).Replace("SSC,2026", "SSC,2025", StringComparison.Ordinal)));

        Assert.Equal(new Mistake(3, "RollNo", $"SSC 2025 roll {roll} already exists."), Assert.Single(await MistakesAsync(issuer, summary.Id)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("results.xls")]
    [InlineData("results.txt")]
    [InlineData("results")]
    public async Task Only_an_xlsx_or_csv_file_is_taken(string? fileName)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        Assert.Equal("Choose an .xlsx or .csv file.", await FileProblemAsync(await UploadAsync(issuer, fileName, Csv(Row()))));
    }

    [Fact]
    public async Task The_file_is_checked_by_what_it_holds_and_not_only_by_its_name()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var oldExcel = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0 };

        Assert.Equal("This is not an Excel workbook. Save it from Excel as .xlsx or .csv.", await FileProblemAsync(await UploadAsync(issuer, "results.xlsx", Csv(Row()), XlsxType)));
        Assert.Equal("This is not an Excel workbook. Save it from Excel as .xlsx or .csv.", await FileProblemAsync(await UploadAsync(issuer, "results.xlsx", oldExcel, XlsxType)));
        Assert.Equal("This is not a CSV text file. Save it from Excel as .xlsx or .csv.", await FileProblemAsync(await UploadAsync(issuer, "results.csv", TestFile("valid_500.xlsx"))));
        Assert.Equal("This is not a CSV text file. Save it from Excel as .xlsx or .csv.", await FileProblemAsync(await UploadAsync(issuer, "results.csv", oldExcel)));
        Assert.Equal("The file could not be read. Save it again from Excel as .xlsx or .csv.", await FileProblemAsync(await UploadAsync(issuer, "results.xlsx", [0x50, 0x4B, 0x03, 0x04, 1, 2, 3], XlsxType)));
    }

    [Fact]
    public async Task An_empty_file_or_one_with_only_the_headings_is_refused()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        Assert.Equal("The file is empty.", await FileProblemAsync(await UploadAsync(issuer, "empty.csv", [])));
        Assert.Equal("The file is empty.", await FileProblemAsync(await UploadAsync(issuer, "blank.csv", "\r\n\r\n"u8.ToArray())));
        Assert.Equal("The file has no rows below the headings.", await FileProblemAsync(await UploadAsync(issuer, "headings.csv", Csv())));
    }

    [Fact]
    public async Task A_heading_that_is_in_the_file_twice_is_refused()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        Assert.Equal(
            "The column GPA is in the file twice.",
            await FileProblemAsync(await UploadAsync(issuer, "twice.csv", Encoding.UTF8.GetBytes($"{Headings},gpa\n{Row()},4.00\n"))));
    }

    [Fact]
    public async Task A_file_of_more_than_ten_thousand_rows_is_refused()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var rows = Enumerable.Range(0, 10_001).Select(i => Row((900_000 + i).ToString(CultureInfo.InvariantCulture))).ToArray();

        Assert.Equal("The file has more than 10,000 rows. Split it into smaller files.", await FileProblemAsync(await UploadAsync(issuer, "big.csv", Csv(rows))));
    }

    [Fact]
    public async Task A_file_larger_than_ten_megabytes_is_refused_before_it_is_read()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await UploadAsync(issuer, "huge.csv", new byte[(10 * 1024 * 1024) + 1]);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("file-too-large", (await AuthClient.ProblemTypeAsync(response))?.Split('/')[^1]);
    }

    /// <summary>The template has 11 columns and no field longer than 150 letters; the host has 256 MB of memory.</summary>
    [Fact]
    public async Task A_sheet_too_wide_a_cell_too_long_or_a_file_of_blank_rows_is_refused_and_says_why()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var wide = Encoding.UTF8.GetBytes($"{Headings},{string.Join(',', Enumerable.Range(1, 40).Select(i => $"Note{i}"))}\n{Row()}\n");
        var longCell = Csv(Row(), Row(name: new string('a', 1001)));
        var blank = Encoding.UTF8.GetBytes($"{Headings}\n{Row()}\n{new string('\n', 100_000)}{Row()}\n");

        Assert.Equal("The file has more than 50 columns. The template has 11.", await FileProblemAsync(await UploadAsync(issuer, "wide.csv", wide)));
        Assert.Equal(
            "Row 3 has a cell of more than 1,000 characters. No column of the template takes that many.",
            await FileProblemAsync(await UploadAsync(issuer, "long.csv", longCell)));
        Assert.Equal(
            "The file has more than 100,000 rows, most of them blank. Delete the blank rows below the last student and save it again.",
            await FileProblemAsync(await UploadAsync(issuer, "blank.csv", blank)));
    }

    /// <summary>A workbook is checked before it is read, and a text found then has no row number yet.</summary>
    [Fact]
    public async Task A_workbook_with_a_text_longer_than_any_cell_is_refused_and_says_why()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var content = ChangeSheet(TestFile("valid_500.xlsx"), xml => xml.Insert(xml.IndexOf("<row ", StringComparison.Ordinal) + 5, $"note=\"{new string('a', 70_000)}\" "));

        Assert.Equal(
            "A cell or note in the file has more than 1,000 characters. No column of the template takes that many.",
            await FileProblemAsync(await UploadAsync(issuer, "long.xlsx", content, XlsxType)));
    }

    /// <summary>Control and direction characters could hide the real end of a name, such as "report\u202Exslx.csv".</summary>
    [Fact]
    public async Task Hidden_characters_are_taken_out_of_the_file_name()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var summary = await UploadedAsync(issuer, "re\u202Esu\u0007lts\u2066.csv", Csv(Row()));

        Assert.Equal("results.csv", summary.FileName);
    }

    /// <summary>A file of nothing but mistakes could fill the database: the first 10,000 reasons are enough to fix it.</summary>
    [Fact]
    public async Task At_most_ten_thousand_reasons_are_kept_for_one_upload()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var wrong = Enumerable.Repeat("XXX,abcd,12,ab,cd,Art,9.9,,,,yesterday", 1_500).ToArray();

        var summary = await UploadedAsync(issuer, "wrong.csv", Csv(wrong));
        var first = (await issuer.GetFromJsonAsync<Paged<Mistake>>($"{Uploads}/{summary.Id}/errors?pageSize=1"))!;

        Assert.Equal((1_500, 0), (summary.InvalidRows, summary.ValidRows));
        Assert.Equal(10_000, first.TotalCount);
        Assert.Equal(new Mistake(2, "ExamType", "Enter SSC or HSC."), first.Items[0]);
    }

    /// <summary>A client that streams the file sends no Content-Length: the body is counted as it comes and stopped at 10 MB.</summary>
    [Fact]
    public async Task A_file_sent_without_its_length_is_taken_and_counted_as_it_comes()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var taken = await issuer.PostAsync($"{Uploads}?fileName=streamed.csv", new UnknownLength(Csv(Row())));
        var tooLarge = await issuer.PostAsync($"{Uploads}?fileName=huge.csv", new UnknownLength(new byte[(10 * 1024 * 1024) + 1]));

        Assert.Equal(HttpStatusCode.Created, taken.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
    }

    [Fact]
    public async Task A_path_that_a_browser_sends_with_the_name_is_not_kept()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var summary = await UploadedAsync(issuer, @"C:\fakepath\results.csv", Csv(Row()));

        Assert.Equal("results.csv", summary.FileName);
    }

    [Fact]
    public async Task The_upload_is_written_to_the_audit_log_with_its_counts()
    {
        var (issuer, user) = await api.SignedInAsync(StaffRoles.Issuer);

        var summary = await UploadedAsync(issuer, "audited.csv", Csv(Row(), Row(gpa: "x")));

        var entry = await api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.EntityId == summary.Id.ToString()));
        Assert.Equal(("BulkUpload", "BulkUpload", user.Id), (entry.Action, entry.EntityType, entry.UserId));
        using var details = JsonDocument.Parse(entry.Details!);
        Assert.Equal(("audited.csv", 2, 1, 1), (
            details.RootElement.GetProperty("fileName").GetString(),
            details.RootElement.GetProperty("totalRows").GetInt32(),
            details.RootElement.GetProperty("validRows").GetInt32(),
            details.RootElement.GetProperty("invalidRows").GetInt32()));
    }

    [Fact]
    public async Task The_uploads_are_listed_newest_first()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var first = await UploadedAsync(issuer, "first.csv", Csv(Row()));
        var second = await UploadedAsync(issuer, "second.csv", Csv(Row()));

        var list = (await issuer.GetFromJsonAsync<Paged<Summary>>($"{Uploads}?pageSize=100"))!;

        var order = list.Items.Select(u => u.Id).ToList();
        Assert.True(order.IndexOf(second.Id) < order.IndexOf(first.Id));
    }

    [Fact]
    public async Task Mistakes_come_in_pages()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);
        var summary = await UploadedAsync(issuer, "pages.csv", Csv(Row(gpa: "x"), Row(gpa: "x"), Row(gpa: "x")));

        var page = (await issuer.GetFromJsonAsync<Paged<Mistake>>($"{Uploads}/{summary.Id}/errors?page=2&pageSize=2"))!;

        Assert.Equal((2, 2, 3), (page.Page, page.PageSize, page.TotalCount));
        Assert.Equal(4, Assert.Single(page.Items).RowNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/errors")]
    [InlineData("/rows")]
    public async Task An_upload_that_does_not_exist_is_not_found(string part)
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var response = await issuer.GetAsync($"{Uploads}/{Guid.NewGuid()}{part}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(StaffRoles.Approver)]
    [InlineData(StaffRoles.Auditor)]
    public async Task Only_an_Issuer_or_a_Super_Admin_may_upload_or_see_uploads(string role)
    {
        var (other, _) = await api.SignedInAsync(role);
        var (admin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);

        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(other, "a.csv", Csv(Row()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Uploads)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(admin, "a.csv", Csv(Row()))).StatusCode);
    }

    [Fact]
    public async Task Without_a_login_nothing_is_taken()
    {
        var response = await UploadAsync(api.CreateHttpsClient(), "a.csv", Csv(Row()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
