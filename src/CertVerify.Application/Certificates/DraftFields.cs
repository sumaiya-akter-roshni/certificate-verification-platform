namespace CertVerify.Application.Certificates;

/// <summary>What an Issuer fills in for a certificate.</summary>
/// <param name="ExamId">The exam: an `id` from `GET /api/v1/exams`. Its year cannot be in the future.</param>
/// <param name="InstitutionId">The school or college: an `id` from `GET /api/v1/institutions`. It must be active.</param>
/// <param name="RollNo">The roll number, up to 20 digits. Send it as text, so that zeros at the start stay.</param>
/// <param name="RegistrationNo">The registration number, up to 20 digits, as text.</param>
/// <param name="StudentGroup">`Science`, `Humanities` or `BusinessStudies`.</param>
/// <param name="Gpa">The result, from 0.00 to 5.00, with at most 2 decimal places.</param>
/// <param name="StudentName">The name of the student, up to 150 characters.</param>
/// <param name="FatherName">The name of the father, up to 150 characters.</param>
/// <param name="MotherName">The name of the mother, up to 150 characters.</param>
/// <param name="DateOfBirth">The date of birth, for example 2010-05-14. It must be more than 10 years ago.</param>
/// <remarks>
/// US-03, US-04, FR-CERT-01. The fields are nullable so that a missing value gets a "required" message instead of a parse error.
/// </remarks>
public sealed record DraftFields(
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
