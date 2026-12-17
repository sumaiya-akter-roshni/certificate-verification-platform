namespace CertVerify.Application.Certificates;

/// <summary>
/// The draft form (US-03, FR-CERT-01). Fields are nullable so that a missing value
/// gets a "required" message instead of a parse error.
/// </summary>
public sealed record CreateDraftCommand(
    Guid? ExamId,
    Guid? InstitutionId,
    string? RollNo,
    string? RegistrationNo,
    string? StudentGroup,
    decimal? Gpa,
    string? StudentName,
    string? FatherName,
    string? MotherName,
    DateOnly? DateOfBirth);
