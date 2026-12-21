using System.Globalization;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;

namespace CertVerify.Application.Tests.BulkUploads;

/// <summary>The columns of an upload (US-11): the example row of the template must itself be a valid row.</summary>
public class UploadColumnsTests
{
    private static string Example(string column) => UploadColumns.All.Single(c => c.Name == column).Example;

    [Fact]
    public void Every_column_has_its_own_name_a_rule_and_an_example()
    {
        Assert.Equal(11, UploadColumns.All.Count);
        Assert.Equal(UploadColumns.All.Count, UploadColumns.All.Select(column => column.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(UploadColumns.All, column => Assert.False(string.IsNullOrWhiteSpace(column.Rule) || string.IsNullOrWhiteSpace(column.Example), column.Name));
    }

    [Fact]
    public void The_example_row_passes_the_draft_rules()
    {
        var example = new DraftFields(
            ExamId: Guid.NewGuid(),
            InstitutionId: Guid.NewGuid(),
            RollNo: Example(UploadColumns.RollNo),
            RegistrationNo: Example(UploadColumns.RegistrationNo),
            StudentGroup: Example(UploadColumns.StudentGroup),
            Gpa: decimal.Parse(Example(UploadColumns.Gpa), CultureInfo.InvariantCulture),
            StudentName: Example(UploadColumns.StudentName),
            FatherName: Example(UploadColumns.FatherName),
            MotherName: Example(UploadColumns.MotherName),
            DateOfBirth: DateOnly.ParseExact(Example(UploadColumns.DateOfBirth), "yyyy-MM-dd", CultureInfo.InvariantCulture));

        var result = new DraftFieldsValidator(TimeProvider.System).Validate(example);

        Assert.True(result.IsValid, string.Join(" ", result.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void The_example_names_a_real_exam_type_and_group_and_a_6_digit_eiin()
    {
        Assert.True(Enum.TryParse<ExamType>(Example(UploadColumns.ExamType), ignoreCase: true, out _));
        Assert.True(Enum.TryParse<StudentGroup>(Example(UploadColumns.StudentGroup), ignoreCase: false, out _));
        Assert.Matches("^[0-9]{6}$", Example(UploadColumns.Eiin));
        Assert.InRange(int.Parse(Example(UploadColumns.ExamYear), CultureInfo.InvariantCulture), 2000, DateTime.UtcNow.Year);
    }

    [Fact]
    public void The_help_text_takes_its_limits_from_the_rules_so_it_cannot_drift()
    {
        string Rule(string column) => UploadColumns.All.Single(c => c.Name == column).Rule;

        Assert.Contains($"up to {DraftFieldsValidator.IdMaxDigits}", Rule(UploadColumns.RollNo));
        Assert.Contains($"up to {DraftFieldsValidator.IdMaxDigits}", Rule(UploadColumns.RegistrationNo));
        Assert.Contains($"at least {DraftFieldsValidator.MinimumAgeAtExam} years", Rule(UploadColumns.DateOfBirth));
        Assert.Contains($"{InstitutionFieldsValidator.EiinLength}-digit", Rule(UploadColumns.Eiin));
        Assert.All(Enum.GetNames<StudentGroup>(), group => Assert.Contains(group, Rule(UploadColumns.StudentGroup)));
        Assert.All(Enum.GetNames<ExamType>(), type => Assert.Contains(type.ToUpperInvariant(), Rule(UploadColumns.ExamType)));
    }

    [Fact]
    public void Numbers_and_dates_are_kept_as_text_so_excel_does_not_change_them()
    {
        string[] text = [UploadColumns.Eiin, UploadColumns.RollNo, UploadColumns.RegistrationNo, UploadColumns.DateOfBirth];

        Assert.Equal(text, UploadColumns.All.Where(column => column.IsText).Select(column => column.Name));
    }
}
