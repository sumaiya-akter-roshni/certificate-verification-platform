using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Application.PublicVerify;

/// <summary>The public fields shown to a verifier. Parents' names, date of birth and registration number never appear.</summary>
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

/// <summary>
/// A certificate number and the registration number that is printed on the same certificate. Numbers are given in
/// order, so a number alone would let anyone read all certificates one after the other.
/// </summary>
public sealed record NumberSearch(string? CertificateNo, string? RegistrationNo);

/// <summary>What a verifier types to find a certificate without its number. Every part is required.</summary>
public sealed record ExamSearch(string? ExamType, int? Year, string? RollNo, string? RegistrationNo);
