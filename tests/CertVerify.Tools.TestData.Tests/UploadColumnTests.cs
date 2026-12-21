using CertVerify.Application.BulkUploads;
using CertVerify.Tools.TestData.Generators;
using CertVerify.Tools.TestData.Writers;
using ClosedXML.Excel;
using Xunit;

namespace CertVerify.Tools.TestData.Tests;

/// <summary>The generated files have the columns of the upload template (US-11), so they can be uploaded as they are.</summary>
public sealed class UploadColumnTests : IDisposable
{
    private static readonly string[] Columns = UploadColumns.All.Select(column => column.Name).ToArray();
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly List<Models.StudentRecord> _students =
        Enumerable.Range(1, 3).Select(index => new StudentDataGenerator().GenerateStudent(index, 2026)).ToList();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_csv_file_has_the_template_columns_in_their_order()
    {
        var file = Path.Combine(_folder, "students.csv");

        new CsvFileWriter().WriteStudents(file, _students);

        var lines = File.ReadAllLines(file);
        Assert.Equal(string.Join(',', Columns), lines[0]);
        Assert.Equal(_students[0].RollNo, lines[1].Split(',')[Array.IndexOf(Columns, UploadColumns.RollNo)]);
        Assert.Equal(_students[0].InstituteEIIN, lines[1].Split(',')[Array.IndexOf(Columns, UploadColumns.Eiin)]);
    }

    [Fact]
    public void An_excel_file_has_the_template_columns_in_their_order()
    {
        var file = Path.Combine(_folder, "students.xlsx");

        new ExcelFileWriter().WriteStudents(file, _students);

        using var workbook = new XLWorkbook(file);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(Columns, Enumerable.Range(1, Columns.Length).Select(column => sheet.Cell(1, column).GetString()));
        Assert.Equal(_students[0].RegistrationNo, sheet.Cell(2, Array.IndexOf(Columns, UploadColumns.RegistrationNo) + 1).GetString());
    }

    [Fact]
    public void The_file_without_gpa_lacks_only_that_column()
    {
        var file = Path.Combine(_folder, "missing.csv");

        new CsvFileWriter().WriteStudentsWithoutGPA(file, _students);

        Assert.Equal(string.Join(',', Columns.Where(column => column != UploadColumns.Gpa)), File.ReadAllLines(file)[0]);
    }

    [Fact]
    public void Every_expected_mistake_names_a_template_column()
    {
        var students = Enumerable.Range(1, 50).Select(index => new StudentDataGenerator().GenerateStudent(index, 2026)).ToList();
        var expectations = new List<Models.ErrorExpectation>();

        new ErrorDataGenerator().GenerateErrors(students, expectations);

        Assert.Equal(50, expectations.Count);

        Assert.All(expectations, expectation => Assert.Contains(expectation.Column, Columns));
    }
}
