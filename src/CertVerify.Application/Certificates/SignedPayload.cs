using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Verification;

namespace CertVerify.Application.Certificates;

/// <summary>
/// Builds the signed payload of a certificate (docs/05_API_Design.md 4.1). Approval uses it to sign;
/// downloads use it to rebuild the same bytes from the stored record and check them against the stored hash.
/// </summary>
public static class SignedPayload
{
    public static CertificatePayload Build(
        Certificate certificate, string certificateNo, ExamType examType, short examYear, string eiin, DateOnly issueDate, ReadOnlySpan<byte> salt) =>
        new(
            certificateNo,
            certificate.StudentName,
            examType.ToString().ToUpperInvariant(),
            examYear,
            certificate.StudentGroup.ToString(),
            eiin,
            CertificatePayload.FormatGpa(certificate.Gpa),
            CertificatePayload.FormatDate(issueDate),
            PrivateDigest.Compute(certificate.FatherName, certificate.MotherName, certificate.DateOfBirth, certificate.RegistrationNo, salt));
}
