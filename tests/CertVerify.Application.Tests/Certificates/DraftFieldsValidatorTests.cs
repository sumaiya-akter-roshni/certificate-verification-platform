using CertVerify.Application.Certificates;

namespace CertVerify.Application.Tests.Certificates;

public class DraftFieldsValidatorTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
    private readonly DraftFieldsValidator _validator = new(new FixedClock(Today));

    private static DraftFields Valid() => new(
        ExamId: Guid.NewGuid(),
        InstitutionId: Guid.NewGuid(),
        RollNo: "104520",
        RegistrationNo: "2122334455",
        StudentGroup: "Science",
        Gpa: 5.00m,
        StudentName: "Student A",
        FatherName: "Father A",
        MotherName: "Mother A",
        DateOfBirth: new DateOnly(2009, 1, 1));

    [Fact]
    public void A_complete_draft_is_valid()
    {
        Assert.True(_validator.Validate(Valid()).IsValid);
    }

    [Theory]
    [InlineData("0.00")]
    [InlineData("5.00")]
    [InlineData("3.5")]
    public void Gpa_inside_the_range_is_accepted(string gpa)
    {
        Assert.True(_validator.Validate(Valid() with { Gpa = decimal.Parse(gpa, System.Globalization.CultureInfo.InvariantCulture) }).IsValid);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("5.01")]
    [InlineData("4.555")]
    public void Gpa_outside_the_range_or_with_3_decimals_is_rejected(string gpa)
    {
        var result = _validator.Validate(Valid() with { Gpa = decimal.Parse(gpa, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.Gpa));
    }

    [Fact]
    public void Every_missing_field_gets_its_own_message()
    {
        var empty = new DraftFields(null, null, null, null, null, null, null, null, null, null);

        var errors = _validator.Validate(empty).Errors;

        Assert.Equal(10, errors.Select(e => e.PropertyName).Distinct().Count());
        Assert.Equal(10, errors.Count);
    }

    [Theory]
    [InlineData("10452A")]
    [InlineData("104 520")]
    [InlineData("123456789012345678901")]
    [InlineData("১০৪৫২০")] // Bangla digits: a search with 0 to 9 would never find the certificate
    public void Roll_must_be_digits(string roll)
    {
        var result = _validator.Validate(Valid() with { RollNo = roll });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.RollNo));
    }

    [Theory]
    [InlineData("21223344A5")]
    [InlineData("২১২২৩৩৪৪৫৫")]
    public void Registration_number_must_be_digits_0_to_9(string registrationNo)
    {
        var result = _validator.Validate(Valid() with { RegistrationNo = registrationNo });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.RegistrationNo));
    }

    [Theory]
    [InlineData("science")]
    [InlineData("BusinessStudies")]
    public void Group_name_is_not_case_sensitive(string group)
    {
        Assert.True(_validator.Validate(Valid() with { StudentGroup = group }).IsValid);
    }

    [Theory]
    [InlineData("Arts")]
    [InlineData("7")]
    [InlineData("0")]
    public void Unknown_group_is_rejected(string group)
    {
        var result = _validator.Validate(Valid() with { StudentGroup = group });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.StudentGroup));
    }

    [Fact]
    public void Date_of_birth_in_the_future_is_rejected()
    {
        var result = _validator.Validate(Valid() with { DateOfBirth = new DateOnly(2027, 1, 1) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.DateOfBirth));
    }

    [Fact]
    public void Names_longer_than_150_characters_are_rejected()
    {
        var result = _validator.Validate(Valid() with { StudentName = new string('a', 151) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(DraftFields.StudentName));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
