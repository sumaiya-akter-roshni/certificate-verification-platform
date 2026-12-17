using CertVerify.Domain.Certificates;
using FluentValidation;

namespace CertVerify.Application.Certificates;

/// <summary>Field rules for a draft (FR-CERT-02). Checks that need the database are in <see cref="CreateDraftHandler"/>.</summary>
public sealed class CreateDraftValidator : AbstractValidator<CreateDraftCommand>
{
    public const decimal MinGpa = 0.00m;
    public const decimal MaxGpa = 5.00m;
    public const int NameMaxLength = 150;
    private const int MinimumAgeAtExam = 10;

    public CreateDraftValidator(TimeProvider clock)
    {
        // One message per field: stop at the first broken rule.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.ExamId).NotEmpty().WithMessage("Choose the exam.");
        RuleFor(c => c.InstitutionId).NotEmpty().WithMessage("Choose the institute.");

        RuleFor(c => c.RollNo)
            .NotEmpty().WithMessage("Enter the roll number.")
            .Matches(@"^\d{1,20}$").WithMessage("Roll number has digits only (up to 20).");

        RuleFor(c => c.RegistrationNo)
            .NotEmpty().WithMessage("Enter the registration number.")
            .Matches(@"^\d{1,20}$").WithMessage("Registration number has digits only (up to 20).");

        RuleFor(c => c.StudentGroup)
            .NotEmpty().WithMessage("Choose the group.")
            .Must(group => Enum.GetNames<StudentGroup>().Contains(group, StringComparer.OrdinalIgnoreCase))
            .When(c => !string.IsNullOrEmpty(c.StudentGroup), ApplyConditionTo.CurrentValidator)
            .WithMessage("Group must be Science, Humanities or BusinessStudies.");

        RuleFor(c => c.Gpa)
            .NotNull().WithMessage("Enter the GPA.")
            .InclusiveBetween(MinGpa, MaxGpa).WithMessage("GPA must be between 0.00 and 5.00.")
            .PrecisionScale(3, 2, ignoreTrailingZeros: true).WithMessage("GPA has at most 2 decimal places.");

        Name(c => c.StudentName, "student's name");
        Name(c => c.FatherName, "father's name");
        Name(c => c.MotherName, "mother's name");

        RuleFor(c => c.DateOfBirth)
            .NotNull().WithMessage("Enter the date of birth.")
            .Must(dob => dob < DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddYears(-MinimumAgeAtExam))
            .When(c => c.DateOfBirth is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage($"Date of birth must be at least {MinimumAgeAtExam} years ago.");
    }

    private void Name(System.Linq.Expressions.Expression<Func<CreateDraftCommand, string?>> field, string label) =>
        RuleFor(field)
            .NotEmpty().WithMessage($"Enter the {label}.")
            .MaximumLength(NameMaxLength).WithMessage($"The {label} is longer than {NameMaxLength} characters.");
}
