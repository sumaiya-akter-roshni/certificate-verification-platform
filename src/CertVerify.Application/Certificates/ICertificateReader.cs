using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>The full record for staff, including the private fields (docs/05_API_Design.md 2.4).</summary>
public sealed record CertificateDetails
{
    public required Guid Id { get; init; }
    public string? CertificateNo { get; init; }
    public required CertificateStatus Status { get; init; }
    public required Guid ExamId { get; init; }
    public required string ExamName { get; init; }
    public required Guid InstitutionId { get; init; }
    public required string InstitutionName { get; init; }
    public required string Eiin { get; init; }
    public required string RollNo { get; init; }
    public required string RegistrationNo { get; init; }
    public required StudentGroup StudentGroup { get; init; }
    public required decimal Gpa { get; init; }
    public required string StudentName { get; init; }
    public required string FatherName { get; init; }
    public required string MotherName { get; init; }
    public required DateOnly DateOfBirth { get; init; }
    public string? RejectionReason { get; init; }
    public required Guid CreatedById { get; init; }
    public required string CreatedByName { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
    public DateTimeOffset? IssuedAt { get; init; }
    public string? ApprovedByName { get; init; }
    public string? KeyId { get; init; }
    public required ulong Version { get; init; }
}

public sealed record CertificateSummary
{
    public required Guid Id { get; init; }
    public string? CertificateNo { get; init; }
    public required CertificateStatus Status { get; init; }
    public required string ExamName { get; init; }
    public required string RollNo { get; init; }
    public required string StudentName { get; init; }
    public required string InstitutionName { get; init; }
    public required decimal Gpa { get; init; }
    public required Guid CreatedById { get; init; }
    public required string CreatedByName { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
}

public interface ICertificateReader
{
    Task<CertificateDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Newest first; the approval queue (PendingApproval) oldest first, so nothing waits forever.</summary>
    Task<PagedResult<CertificateSummary>> ListAsync(CertificateStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
}
