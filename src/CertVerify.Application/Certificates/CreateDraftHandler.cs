using System.Text.Json;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using FluentValidation;

namespace CertVerify.Application.Certificates;

/// <summary>US-03: an Issuer saves a new certificate as Draft.</summary>
public sealed class CreateDraftHandler(
    IValidator<CreateDraftCommand> validator,
    IMasterDataReader masterData,
    ICertificateRepository certificates,
    IAuditLog audit,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public const string DuplicateRollConstraint = "IX_Certificates_ExamId_RollNo";

    public async Task<CreateDraftResult> HandleAsync(CreateDraftCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Creating a draft needs a logged-in user.");

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return Invalid(validation.Errors.Select(e => (e.PropertyName, e.ErrorMessage)));
        }

        var exam = await masterData.FindExamAsync(command.ExamId!.Value, cancellationToken);
        var fieldErrors = new List<(string Field, string Message)>();
        if (exam is null)
        {
            fieldErrors.Add((nameof(command.ExamId), "This exam does not exist."));
        }
        else if (exam.Year > clock.GetUtcNow().Year)
        {
            fieldErrors.Add((nameof(command.ExamId), "The passing year cannot be in the future."));
        }
        if (!await masterData.IsActiveInstitutionAsync(command.InstitutionId!.Value, cancellationToken))
        {
            fieldErrors.Add((nameof(command.InstitutionId), "This institute does not exist or is not active."));
        }
        if (fieldErrors.Count > 0)
        {
            return Invalid(fieldErrors);
        }

        var rollNo = command.RollNo!.Trim();
        if (await certificates.RollExistsAsync(exam!.Id, rollNo, cancellationToken))
        {
            return Duplicate(exam, rollNo);
        }

        var certificate = NewDraft(command, rollNo, userId);
        certificates.Add(certificate);
        try
        {
            await audit.WriteAsync(
                new AuditEntry(AuditActions.Create, "Certificate", certificate.Id.ToString(), new { exam = exam.DisplayName, rollNo }),
                cancellationToken);
        }
        catch (UniqueConstraintException e) when (e.ConstraintName == DuplicateRollConstraint)
        {
            // Someone saved the same roll between our check and our save.
            return Duplicate(exam, rollNo);
        }

        return new CreateDraftResult(CreateDraftStatus.Created, certificate.Id);
    }

    private Certificate NewDraft(CreateDraftCommand command, string rollNo, Guid userId) => new()
    {
        Id = Guid.NewGuid(),
        ExamId = command.ExamId!.Value,
        InstitutionId = command.InstitutionId!.Value,
        RollNo = rollNo,
        RegistrationNo = command.RegistrationNo!.Trim(),
        StudentGroup = Enum.Parse<StudentGroup>(command.StudentGroup!.Trim(), ignoreCase: true),
        Gpa = command.Gpa!.Value,
        StudentName = command.StudentName!.Trim(),
        FatherName = command.FatherName!.Trim(),
        MotherName = command.MotherName!.Trim(),
        DateOfBirth = command.DateOfBirth!.Value,
        Status = CertificateStatus.Draft,
        CreatedById = userId,
        CreatedAt = clock.GetUtcNow(),
    };

    private static CreateDraftResult Duplicate(ExamItem exam, string rollNo) =>
        new(CreateDraftStatus.DuplicateRoll, Message: $"{exam.DisplayName} roll {rollNo} already exists.");

    private static CreateDraftResult Invalid(IEnumerable<(string Field, string Message)> errors) =>
        new(CreateDraftStatus.Invalid, Errors: errors
            .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.Field))
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).Distinct().ToArray()));
}
