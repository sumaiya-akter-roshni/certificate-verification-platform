
using ClosedXML.Excel;
using CertVerify.Tools.TestData.Generators;
using CertVerify.Tools.TestData.Writers;
using Xunit;

namespace CertVerify.Tools.TestData.Tests;

public class WriterTests
{
    [Fact]
    public void WriteStudents_ShouldCreateCorrectCsvFile()
    {
        string folder = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString());

        Directory.CreateDirectory(folder);

        try
        {
            var generator = new StudentDataGenerator();
            var students = Enumerable.Range(1, 5)
                .Select(i => generator.GenerateStudent(i, 2026))
                .ToList();

            string filePath = Path.Combine(folder, "students.csv");

            new CsvFileWriter().WriteStudents(filePath, students);

            Assert.True(File.Exists(filePath));

            var lines = File.ReadAllLines(filePath);

            Assert.Equal(6, lines.Length);
            Assert.Contains("GPA", lines[0]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void WriteInstitutions_ShouldCreateThirtyRows()
    {
        string folder = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString());

        Directory.CreateDirectory(folder);

        try
        {
            var institutions = new InstitutionGenerator()
                .GenerateInstitutions();

            string filePath = Path.Combine(folder, "institutions.csv");

            new CsvFileWriter().WriteInstitutions(filePath, institutions);

            var lines = File.ReadAllLines(filePath);

            Assert.Equal(31, lines.Length);
            Assert.Contains("EIIN", lines[0]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void WriteStudentsWithoutGPA_ShouldExcludeGPAColumn()
    {
        string folder = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString());

        Directory.CreateDirectory(folder);

        try
        {
            var students = Enumerable.Range(1, 5)
                .Select(i => new StudentDataGenerator()
                    .GenerateStudent(i, 2026))
                .ToList();

            string filePath = Path.Combine(folder, "missing.csv");

            new CsvFileWriter()
                .WriteStudentsWithoutGPA(filePath, students);

            var lines = File.ReadAllLines(filePath);

            Assert.Equal(6, lines.Length);
            Assert.DoesNotContain("GPA", lines[0]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void WriteStudents_ShouldCreateCorrectExcelFile()
    {
        string folder = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString());

        Directory.CreateDirectory(folder);

        try
        {
            var students = Enumerable.Range(1, 5)
                .Select(i => new StudentDataGenerator()
                    .GenerateStudent(i, 2026))
                .ToList();

            string filePath = Path.Combine(folder, "students.xlsx");

            new ExcelFileWriter().WriteStudents(filePath, students);

            Assert.True(File.Exists(filePath));

            using var workbook = new XLWorkbook(filePath);
            var worksheet = workbook.Worksheet("Students");

            Assert.Equal("ExamType", worksheet.Cell(1, 1).GetString());
            Assert.Equal("GPA", worksheet.Cell(1, 7).GetString());
            Assert.Equal("DateOfBirth", worksheet.Cell(1, 11).GetString());
            Assert.Equal(6, worksheet.LastRowUsed()!.RowNumber());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
