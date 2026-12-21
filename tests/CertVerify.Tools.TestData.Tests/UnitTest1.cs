
using CertVerify.Tools.TestData.Generators;
using Xunit;

namespace CertVerify.Tools.TestData.Tests;

public class UnitTest1
{
    [Fact]
    public void GenerateStudent_ShouldReturnValidStudent()
    {
        var generator = new StudentDataGenerator();

        var student = generator.GenerateStudent(1, 2026);

        Assert.Contains(student.ExamType, new[] { "SSC", "HSC" });
        Assert.InRange(student.PassingYear, 2015, 2026);
        Assert.Equal("000001", student.RollNo);
        Assert.Equal(10, student.RegistrationNo.Length);
        Assert.False(string.IsNullOrWhiteSpace(student.StudentName));
        Assert.False(string.IsNullOrWhiteSpace(student.FatherName));
        Assert.False(string.IsNullOrWhiteSpace(student.MotherName));
        Assert.Contains(student.Group,
            new[] { "Science", "Humanities", "BusinessStudies" });
        Assert.InRange(int.Parse(student.InstituteEIIN), 108001, 108030);
        Assert.InRange(student.GPA, 0m, 5m);
    }

    [Fact]
    public void GenerateStudents_ShouldHaveUniqueRollNumbers()
    {
        var generator = new StudentDataGenerator();

        var students = Enumerable.Range(1, 10000)
            .Select(i => generator.GenerateStudent(i, 2026))
            .ToList();

        var duplicateGroups = students
            .GroupBy(s => $"{s.ExamType}|{s.PassingYear}|{s.RollNo}")
            .Where(g => g.Count() > 1);

        Assert.Empty(duplicateGroups);
    }

    [Fact]
    public void GenerateInstitutions_ShouldReturnThirtyInstitutions()
    {
        var generator = new InstitutionGenerator();

        var institutions = generator.GenerateInstitutions();

        Assert.Equal(30, institutions.Count);
        Assert.Equal(30, institutions.Select(i => i.EIIN).Distinct().Count());
        Assert.All(institutions, institution =>
        {
            Assert.InRange(int.Parse(institution.EIIN), 108001, 108030);
            Assert.False(string.IsNullOrWhiteSpace(institution.Name));
            Assert.False(string.IsNullOrWhiteSpace(institution.District));
        });
    }

    [Fact]
    public void GenerateErrors_ShouldReturnFiftyRowsAndFiftyExpectations()
    {
        var studentGenerator = new StudentDataGenerator();
        var errorGenerator = new ErrorDataGenerator();

        var validStudents = Enumerable.Range(1, 500)
            .Select(i => studentGenerator.GenerateStudent(i, 2026))
            .ToList();

        var expectations = new List<CertVerify.Tools.TestData.Models.ErrorExpectation>();

        var errors = errorGenerator.GenerateErrors(validStudents, expectations);

        Assert.Equal(50, errors.Count);
        Assert.Equal(50, expectations.Count);

        Assert.Equal(10, expectations.Count(e => e.Column == "GPA"));
        Assert.Equal(10, expectations.Count(e => e.Column == "RollNo"));
        Assert.Equal(10, expectations.Count(e => e.Column == "StudentName"));
        Assert.Equal(10, expectations.Count(e => e.Column == "DateOfBirth"));
        Assert.Equal(10, expectations.Count(e => e.Column == "InstituteEIIN"));

        Assert.Equal(Enumerable.Range(2, 50),
            expectations.Select(e => e.RowNumber));
    }

    [Fact]
    public void GenerateErrors_ShouldContainExpectedInvalidValues()
    {
        var studentGenerator = new StudentDataGenerator();
        var errorGenerator = new ErrorDataGenerator();

        var validStudents = Enumerable.Range(1, 500)
            .Select(i => studentGenerator.GenerateStudent(i, 2026))
            .ToList();

        var expectations = new List<CertVerify.Tools.TestData.Models.ErrorExpectation>();

        var errors = errorGenerator.GenerateErrors(validStudents, expectations);

        Assert.Equal(10, errors.Count(s => s.GPA == 5.50m));
        Assert.Equal(10, errors.Count(s => s.StudentName == ""));
        Assert.Equal(10, errors.Count(s => s.DateOfBirth == "2009-13-40"));
        Assert.Equal(10, errors.Count(s => s.InstituteEIIN == "999999"));
    }
}
