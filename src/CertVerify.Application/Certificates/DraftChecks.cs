using System.Text.Json;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using FluentValidation;

namespace CertVerify.Application.Certificates;

/// <summary>Rules shared by create and edit: field rules, then the ones that need the database (FR-CERT-02, FR-CERT-03).</summary>
public sealed class DraftChecks(
    IValidator<DraftFields> validator,
    IMasterDataReader masterData,
    ICertificateRepository certificates,
    TimeProvider clock)
{
    /// <summary>Returns the exam when every rule passes, or the failure to send back.</summary>
    /// <param name="existingId">The draft being edited, so its own roll is not counted as a duplicate.</param>
    public async Task<(ExamItem? Exam, DraftResult? Failure)> RunAsync(DraftFields fields, Guid? existingId, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(fields, cancellationToken);
        if (!validation.IsValid)
        {
            return (null, Invalid(validation.Errors.Select(e => (e.PropertyName, e.ErrorMessage))));
        }

        var exam = await masterData.FindExamAsync(fields.ExamId!.Value, cancellationToken);
        var errors = new List<(string Field, string Message)>();
        if (exam is null)
        {
            errors.Add((nameof(fields.ExamId), "This exam does not exist."));
        }
        else if (exam.Year > clock.GetUtcNow().Year)
        {
            errors.Add((nameof(fields.ExamId), "The passing year cannot be in the future."));
        }
        if (!await masterData.IsActiveInstitutionAsync(fields.InstitutionId!.Value, cancellationToken))
        {
            errors.Add((nameof(fields.InstitutionId), "This institute does not exist or is not active."));
        }
        if (errors.Count > 0)
        {
            return (null, Invalid(errors));
        }

        if (await certificates.RollExistsAsync(exam!.Id, fields.RollNo!.Trim(), existingId, cancellationToken))
        {
            return (null, Duplicate(exam, fields.RollNo.Trim()));
        }

        return (exam, null);
    }

    public static DraftResult Duplicate(ExamItem exam, string rollNo) =>
        new(DraftStatus.DuplicateRoll, Message: DuplicateMessage(exam, rollNo));

    /// <summary>The same words for a draft typed by hand and for a row of an uploaded file.</summary>
    public static string DuplicateMessage(ExamItem exam, string rollNo) => $"{exam.DisplayName} roll {rollNo} already exists.";

    /// <summary>Null when the user may change this certificate; otherwise the reason they may not.</summary>
    public static DraftResult? CannotChange(Certificate? certificate, Guid userId) => certificate switch
    {
        null => DraftResult.NotFound,
        { CreatedById: var creator } when creator != userId => DraftResult.NotCreator,
        { Status: not CertificateStatus.Draft } => new(DraftStatus.WrongStatus, Message: $"Certificate is {certificate.Status}, not Draft."),
        _ => null,
    };

    private static DraftResult Invalid(IEnumerable<(string Field, string Message)> errors) =>
        new(DraftStatus.Invalid, Errors: errors
            .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.Field))
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).Distinct().ToArray()));
}
