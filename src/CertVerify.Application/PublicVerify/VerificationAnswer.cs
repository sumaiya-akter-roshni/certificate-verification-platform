using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Application.PublicVerify;

/// <summary>What everyone may see of a certificate. The names of the parents, the date of birth and the registration number are never shown.</summary>
/// <param name="CertificateNo">The certificate number.</param>
/// <param name="StudentName">The name of the student.</param>
/// <param name="Exam">`SSC` or `HSC`.</param>
/// <param name="Year">The year of the exam.</param>
/// <param name="Group">`Science`, `Humanities` or `BusinessStudies`.</param>
/// <param name="Institute">The name of the school or college.</param>
/// <param name="Eiin">The 6-digit number of the school or college.</param>
/// <param name="Gpa">The result, from 0.00 to 5.00.</param>
/// <param name="IssuedAt">The day it was issued.</param>
public sealed record PublicCertificate(
    string CertificateNo,
    string StudentName,
    string Exam,
    int Year,
    string Group,
    string Institute,
    string Eiin,
    decimal Gpa,
    DateOnly IssuedAt);

/// <summary>
/// Exactly one result (docs/05_API_Design.md section 3). Tampered and Invalid carry no certificate data;
/// Revoked carries the date only, never the internal reason.
/// </summary>
public sealed record VerificationAnswer(
    VerificationResult Result,
    DateTimeOffset CheckedAt,
    PublicCertificate? Certificate = null,
    DateOnly? RevokedAt = null,
    string? KeyId = null);

/// <summary>A certificate number and the registration number that is printed on the same certificate.</summary>
/// <remarks>Numbers are given in order, so a number alone would let anyone read all certificates one after the other.</remarks>
/// <param name="CertificateNo">For example `DEB-2026-0000001`.</param>
/// <param name="RegistrationNo">The registration number of the student, digits only.</param>
public sealed record NumberSearch(string? CertificateNo, string? RegistrationNo);

/// <summary>What a verifier types to find a certificate without its number.</summary>
/// <param name="ExamType">`SSC` or `HSC`.</param>
/// <param name="Year">The year of the exam.</param>
/// <param name="RollNo">The roll number, digits only.</param>
/// <param name="RegistrationNo">The registration number, digits only.</param>
public sealed record ExamSearch(string? ExamType, int? Year, string? RollNo, string? RegistrationNo);
