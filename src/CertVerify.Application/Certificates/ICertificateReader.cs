using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>The full record for staff, including the private fields (docs/05_API_Design.md 2.4).</summary>
public sealed record CertificateDetails(
    Guid Id,
    string? CertificateNo,
    CertificateStatus Status,
    Guid ExamId,
    string ExamName,
    Guid InstitutionId,
    string InstitutionName,
    string Eiin,
    string RollNo,
    string RegistrationNo,
    StudentGroup StudentGroup,
    decimal Gpa,
    string StudentName,
    string FatherName,
    string MotherName,
    DateOnly DateOfBirth,
    string? RejectionReason,
    Guid CreatedById,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? IssuedAt,
    string? ApprovedByName,
    string? KeyId,
    uint Version);

public sealed record CertificateSummary(
    Guid Id,
    string? CertificateNo,
    CertificateStatus Status,
    string ExamName,
    string RollNo,
    string StudentName,
    string InstitutionName,
    decimal Gpa,
    Guid CreatedById,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public interface ICertificateReader
{
    Task<CertificateDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Newest first; the approval queue (PendingApproval) oldest first, so nothing waits forever.</summary>
    Task<PagedResult<CertificateSummary>> ListAsync(CertificateStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
}
