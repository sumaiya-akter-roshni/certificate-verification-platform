using CertVerify.Application.BulkUploads;
using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Exams;

namespace CertVerify.Application.Tests.BulkUploads;

/// <summary>US-12: every row of an upload is checked with the rules of a single draft, and each mistake names its row and column.</summary>
public class BulkRowChecksTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
    private static readonly ExamItem Ssc2026 = new(Guid.NewGuid(), ExamType.Ssc, 2026, "SSC 2026");
    private static readonly ExamItem Hsc2025 = new(Guid.NewGuid(), ExamType.Hsc, 2025, "HSC 2025");
    private static readonly InstitutionItem School = new(Guid.NewGuid(), "100417", "Model School", "Dhaka", IsActive: true);
    private static readonly InstitutionItem Closed = new(Guid.NewGuid(), "100999", "Closed School", "Dhaka", IsActive: false);

    private readonly BulkRowChecks _checks = new(new DraftFieldsValidator(new FixedClock(Today)), new FixedClock(Today));

    private static UploadRow Row(int number, params (string Column, string Value)[] changes)
    {
        var cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [UploadColumns.ExamType] = "SSC",
            [UploadColumns.ExamYear] = "2026",
            [UploadColumns.Eiin] = "100417",
            [UploadColumns.RollNo] = $"{104500 + number}",
            [UploadColumns.RegistrationNo] = "2122334455",
            [UploadColumns.StudentGroup] = "Science",
            [UploadColumns.Gpa] = "4.83",
            [UploadColumns.StudentName] = "Nusrat Jahan",
            [UploadColumns.FatherName] = "Abdul Karim",
            [UploadColumns.MotherName] = "Salma Begum",
            [UploadColumns.DateOfBirth] = "2010-05-14",
        };
        foreach (var (column, value) in changes)
        {
            cells[column] = value;
        }
        return new UploadRow(number, cells);
    }

    private RowChecks Check(params UploadRow[] rows) => _checks.Check(rows, [Ssc2026, Hsc2025], [School, Closed]);

    private static RowError Single(RowChecks result) => Assert.Single(result.Errors);

    [Fact]
    public void A_correct_row_becomes_a_draft_of_its_exam_and_institute()
    {
        var result = Check(Row(2));

        Assert.Empty(result.Errors);
        var row = Assert.Single(result.Valid);
        Assert.Equal(2, row.RowNumber);
        Assert.Equal(Ssc2026, row.Exam);
        Assert.Equal(new DraftFields(Ssc2026.Id, School.Id, "104502", "2122334455", "Science", 4.83m, "Nusrat Jahan", "Abdul Karim", "Salma Begum", new DateOnly(2010, 5, 14)), row.Fields);
    }

    [Fact]
    public void Cells_are_trimmed_and_the_exam_type_and_group_may_be_written_in_any_case()
    {
        var result = Check(Row(2, (UploadColumns.ExamType, " hsc "), (UploadColumns.ExamYear, "2025"), (UploadColumns.RollNo, " 7 "), (UploadColumns.StudentName, "  Rafiq  ")));

        var row = Assert.Single(result.Valid);
        Assert.Equal(Hsc2025, row.Exam);
        Assert.Equal("7", row.Fields.RollNo);
        Assert.Equal("Rafiq", row.Fields.StudentName);
    }

    [Theory]
    [InlineData(UploadColumns.ExamType, "", "Enter SSC or HSC.")]
    [InlineData(UploadColumns.ExamType, "JSC", "Enter SSC or HSC.")]
    [InlineData(UploadColumns.ExamType, "1", "Enter SSC or HSC.")]
    [InlineData(UploadColumns.ExamYear, "", "Enter the year of the exam, like 2026.")]
    [InlineData(UploadColumns.ExamYear, "twenty", "Enter the year of the exam, like 2026.")]
    [InlineData(UploadColumns.ExamYear, "2019", "SSC 2019 is not listed under Exams and institutes.")]
    [InlineData(UploadColumns.Eiin, "", "Enter the EIIN of the institute.")]
    [InlineData(UploadColumns.Eiin, "123456", "No institute has the EIIN 123456.")]
    [InlineData(UploadColumns.Eiin, "100999", "The institute with the EIIN 100999 is not active.")]
    [InlineData(UploadColumns.RollNo, "", "Enter the roll number.")]
    [InlineData(UploadColumns.RollNo, "10A", "Roll number has digits only (up to 20).")]
    [InlineData(UploadColumns.RegistrationNo, "12-34", "Registration number has digits only (up to 20).")]
    [InlineData(UploadColumns.StudentGroup, "Arts", "Group must be Science, Humanities or BusinessStudies.")]
    [InlineData(UploadColumns.Gpa, "", "Enter the GPA.")]
    [InlineData(UploadColumns.Gpa, "A+", "The GPA is a number, like 4.83.")]
    [InlineData(UploadColumns.Gpa, "5.50", "GPA must be between 0.00 and 5.00.")]
    [InlineData(UploadColumns.Gpa, "4.567", "GPA has at most 2 decimal places.")]
    [InlineData(UploadColumns.StudentName, "", "Enter the student's name.")]
    [InlineData(UploadColumns.MotherName, "", "Enter the mother's name.")]
    [InlineData(UploadColumns.DateOfBirth, "14/05/2010", "Write the date of birth as year-month-day, like 2010-05-14.")]
    [InlineData(UploadColumns.DateOfBirth, "2020-01-01", "Date of birth must be at least 10 years ago.")]
    public void A_wrong_cell_gives_its_row_its_column_and_the_reason(string column, string value, string message)
    {
        var result = Check(Row(7, (column, value)));

        Assert.Empty(result.Valid);
        Assert.Equal(new RowError(7, column, message), Single(result));
    }

    [Fact]
    public void A_name_longer_than_the_rule_allows_is_refused()
    {
        var result = Check(Row(3, (UploadColumns.FatherName, new string('a', DraftFieldsValidator.NameMaxLength + 1))));

        Assert.Equal(new RowError(3, UploadColumns.FatherName, "The father's name is longer than 150 characters."), Single(result));
    }

    [Fact]
    public void Every_wrong_cell_of_a_row_is_reported_and_the_row_counts_once()
    {
        var result = Check(Row(4, (UploadColumns.Gpa, "9"), (UploadColumns.StudentName, ""), (UploadColumns.Eiin, "000000")), Row(5));

        Assert.Equal([UploadColumns.Eiin, UploadColumns.Gpa, UploadColumns.StudentName], result.Errors.Select(error => error.Column).Order());
        Assert.All(result.Errors, error => Assert.Equal(4, error.RowNumber));
        Assert.Equal(5, Assert.Single(result.Valid).RowNumber);
        Assert.Equal(1, result.InvalidRows);
    }

    [Fact]
    public void An_exam_year_in_the_future_is_refused_like_a_single_draft()
    {
        var future = new ExamItem(Guid.NewGuid(), ExamType.Ssc, 2027, "SSC 2027");

        var result = _checks.Check([Row(2, (UploadColumns.ExamYear, "2027"))], [future], [School]);

        Assert.Equal(new RowError(2, UploadColumns.ExamYear, "The passing year cannot be in the future."), Single(result));
    }

    [Fact]
    public void A_roll_that_an_earlier_row_of_the_same_exam_has_is_refused_and_names_that_row()
    {
        var result = Check(
            Row(2, (UploadColumns.RollNo, "555")),
            Row(3),
            Row(4, (UploadColumns.RollNo, "555")),
            Row(5, (UploadColumns.RollNo, "555"), (UploadColumns.ExamType, "HSC"), (UploadColumns.ExamYear, "2025")),
            Row(6, (UploadColumns.RollNo, "555")));

        Assert.Equal([2, 3, 5], result.Valid.Select(row => row.RowNumber));
        Assert.Equal(
            [new RowError(4, UploadColumns.RollNo, "SSC 2026 roll 555 is already in row 2 of this file."),
             new RowError(6, UploadColumns.RollNo, "SSC 2026 roll 555 is already in row 2 of this file.")],
            result.Errors);
    }

    [Fact]
    public void The_first_row_keeps_its_roll_even_when_another_cell_of_it_is_wrong()
    {
        var result = Check(Row(2, (UploadColumns.RollNo, "555"), (UploadColumns.Gpa, "5.50")), Row(3, (UploadColumns.RollNo, "555")));

        Assert.Equal(
            [new RowError(2, UploadColumns.Gpa, "GPA must be between 0.00 and 5.00."),
             new RowError(3, UploadColumns.RollNo, "SSC 2026 roll 555 is already in row 2 of this file.")],
            result.Errors);
    }

    [Fact]
    public void Rows_whose_roll_is_already_saved_are_moved_to_the_mistakes()
    {
        var checkedRows = Check(Row(2), Row(3), Row(4));

        var result = checkedRows.WithoutSaved(new HashSet<(Guid, string)> { (Ssc2026.Id, "104503") });

        Assert.Equal([2, 4], result.Valid.Select(row => row.RowNumber));
        Assert.Equal(new RowError(3, UploadColumns.RollNo, "SSC 2026 roll 104503 already exists."), Single(result));
        Assert.Equal(1, result.InvalidRows);
    }

    [Fact]
    public void Errors_are_listed_by_row_and_then_in_the_order_of_the_columns()
    {
        var result = Check(Row(9, (UploadColumns.DateOfBirth, "x"), (UploadColumns.ExamType, "x")), Row(3, (UploadColumns.Gpa, "x")));

        Assert.Equal(
            [(3, UploadColumns.Gpa), (9, UploadColumns.ExamType), (9, UploadColumns.DateOfBirth)],
            result.Errors.Select(error => (error.RowNumber, error.Column)));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("10041A")]
    public void An_eiin_that_is_not_six_digits_is_refused_without_repeating_it(string eiin)
    {
        var result = Check(Row(2, (UploadColumns.Eiin, eiin)));

        Assert.Equal(new RowError(2, UploadColumns.Eiin, "The EIIN has 6 digits."), Single(result));
    }

    [Fact]
    public void A_roll_with_leading_zeros_is_kept_as_written()
    {
        var result = Check(Row(2, (UploadColumns.RollNo, "000501")));

        Assert.Equal("000501", Assert.Single(result.Valid).Fields.RollNo);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
