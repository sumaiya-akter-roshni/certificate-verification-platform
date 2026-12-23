using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using FluentValidation;
using FluentValidation.Results;

namespace CertVerify.Application.MasterData;

/// <summary>A new exam.</summary>
/// <param name="Type">`SSC` or `HSC`.</param>
/// <param name="Year">The year of the exam, from 1990 to next year.</param>
public sealed record ExamFields(string? Type, int? Year);

/// <summary>A new school or college.</summary>
/// <param name="Eiin">Its number, 6 digits. Each institute has its own.</param>
/// <param name="Name">Its name as it is printed on certificates, up to 200 characters.</param>
/// <param name="District">The district it is in, up to 50 characters.</param>
public sealed record InstitutionFields(string? Eiin, string? Name, string? District);

/// <summary>What to change about an institute.</summary>
/// <param name="IsActive">False closes the institute, true opens it again.</param>
public sealed record InstitutionChange(bool? IsActive);

public enum MasterDataStatus
{
    Done,
    Invalid,
    NotFound,
    AlreadyExists,
}

public sealed record MasterDataResult<T>(MasterDataStatus Status, T? Item = null, string? Message = null, ValidationResult? Errors = null)
    where T : class;

/// <summary>Adds exams and institutions. <see cref="IAuditLog.WriteAsync"/> saves them together with the audit entry.</summary>
public interface IMasterDataRepository
{
    void Add(Exam exam);

    void Add(Institution institution);

    Task<Institution?> FindInstitutionAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// A Super Admin adds an exam year or an institute, and switches an institute off when it closes. A name or code never
/// changes: it is part of what was signed, so every certificate of that institute would show Tampered.
/// </summary>
public sealed class ManageMasterDataHandler(
    IMasterDataRepository masterData,
    IAuditLog audit,
    IMapper mapper,
    IValidator<ExamFields> examValidator,
    IValidator<InstitutionFields> institutionValidator,
    IValidator<InstitutionChange> changeValidator)
{
    public async Task<MasterDataResult<ExamItem>> AddExamAsync(ExamFields fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (examValidator.Validate(fields) is { IsValid: false } errors)
        {
            return new(MasterDataStatus.Invalid, Errors: errors);
        }

        var type = Enum.Parse<ExamType>(fields.Type!, ignoreCase: true);
        var exam = new Exam { Id = Guid.NewGuid(), Type = type, Year = (short)fields.Year!.Value, DisplayName = $"{type.ToString().ToUpperInvariant()} {fields.Year}" };
        masterData.Add(exam);
        return await SaveAsync(new AuditEntry(AuditActions.Create, AuditEntities.Exam, exam.Id.ToString(), new { exam = exam.DisplayName }), cancellationToken)
            ? new(MasterDataStatus.Done, mapper.Map<ExamItem>(exam))
            : new(MasterDataStatus.AlreadyExists, Message: $"{exam.DisplayName} already exists.");
    }

    public async Task<MasterDataResult<InstitutionItem>> AddInstitutionAsync(InstitutionFields fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (institutionValidator.Validate(fields) is { IsValid: false } errors)
        {
            return new(MasterDataStatus.Invalid, Errors: errors);
        }

        var institution = new Institution { Id = Guid.NewGuid(), Eiin = fields.Eiin!.Trim(), Name = fields.Name!.Trim(), District = fields.District!.Trim() };
        masterData.Add(institution);
        var entry = new AuditEntry(AuditActions.Create, AuditEntities.Institution, institution.Id.ToString(), new { institution.Eiin, institution.Name });
        return await SaveAsync(entry, cancellationToken)
            ? new(MasterDataStatus.Done, mapper.Map<InstitutionItem>(institution))
            : new(MasterDataStatus.AlreadyExists, Message: $"There is already an institute with EIIN {institution.Eiin}.");
    }

    public async Task<MasterDataResult<InstitutionItem>> ChangeInstitutionAsync(Guid id, InstitutionChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (changeValidator.Validate(change) is { IsValid: false } errors)
        {
            return new(MasterDataStatus.Invalid, Errors: errors);
        }

        var institution = await masterData.FindInstitutionAsync(id, cancellationToken);
        if (institution is null)
        {
            return new(MasterDataStatus.NotFound, Message: "This institute does not exist.");
        }

        var isActive = change.IsActive!.Value;
        if (institution.IsActive != isActive)
        {
            institution.IsActive = isActive;
            var details = new { institution.Eiin, institution.Name, changes = new { isActive = new { from = !isActive, to = isActive } } };
            await audit.WriteAsync(new AuditEntry(AuditActions.Update, AuditEntities.Institution, id.ToString(), details), cancellationToken);
        }
        return new(MasterDataStatus.Done, mapper.Map<InstitutionItem>(institution));
    }

    /// <summary>False when a unique rule of the database refused it.</summary>
    private async Task<bool> SaveAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await audit.WriteAsync(entry, cancellationToken);
            return true;
        }
        catch (UniqueConstraintException)
        {
            return false;
        }
    }
}

public sealed class ExamFieldsValidator : AbstractValidator<ExamFields>
{
    private const int FirstYear = 1990;

    public ExamFieldsValidator(TimeProvider clock)
    {
        RuleFor(f => f.Type)
            .Must(type => Enum.GetNames<ExamType>().Contains(type, StringComparer.OrdinalIgnoreCase)).WithMessage("Choose SSC or HSC.");
        RuleFor(f => f.Year)
            .Must(year => year >= FirstYear && year <= BoardCalendar.Today(clock.GetUtcNow()).Year + 1)
            .WithMessage($"The year is from {FirstYear} to next year.");
    }
}

public sealed class InstitutionFieldsValidator : AbstractValidator<InstitutionFields>
{
    public const int EiinLength = 6;
    private static readonly string EiinPattern = $@"^\s*[0-9]{{{EiinLength}}}\s*$";

    public InstitutionFieldsValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(f => f.Eiin)
            .NotEmpty().WithMessage("Enter the EIIN.")
            .Matches(EiinPattern).WithMessage($"The EIIN has {EiinLength} digits.");
        RuleFor(f => f.Name)
            .NotEmpty().WithMessage("Enter the name.")
            .MaximumLength(200).WithMessage("The name is too long.");
        RuleFor(f => f.District)
            .NotEmpty().WithMessage("Enter the district.")
            .MaximumLength(50).WithMessage("The district is too long.");
    }
}

public sealed class InstitutionChangeValidator : AbstractValidator<InstitutionChange>
{
    public InstitutionChangeValidator() => RuleFor(c => c.IsActive).NotNull().WithMessage("Say if the institute is active.");
}
