using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>A certificate with all its fields, for the staff. The public sees only a part of them.</summary>
public sealed record CertificateDetails
{
    /// <summary>The id of the certificate, for the addresses of this API.</summary>
    public required Guid Id { get; init; }

    /// <summary>The number on the certificate, for example `DEB-2026-0000001`. Null until it is issued.</summary>
    public string? CertificateNo { get; init; }

    /// <summary>Where it stands.</summary>
    public required CertificateStatus Status { get; init; }

    /// <summary>The id of the exam.</summary>
    public required Guid ExamId { get; init; }

    /// <summary>The name of the exam, for example `SSC 2026`.</summary>
    public required string ExamName { get; init; }

    /// <summary>The id of the school or college.</summary>
    public required Guid InstitutionId { get; init; }

    /// <summary>The name of the school or college.</summary>
    public required string InstitutionName { get; init; }

    /// <summary>The 6-digit number of the school or college.</summary>
    public required string Eiin { get; init; }

    /// <summary>The roll number.</summary>
    public required string RollNo { get; init; }

    /// <summary>The registration number. Private.</summary>
    public required string RegistrationNo { get; init; }

    /// <summary>The group the student was in.</summary>
    public required StudentGroup StudentGroup { get; init; }

    /// <summary>The result, from 0.00 to 5.00.</summary>
    public required decimal Gpa { get; init; }

    /// <summary>The name of the student.</summary>
    public required string StudentName { get; init; }

    /// <summary>The name of the father. Private.</summary>
    public required string FatherName { get; init; }

    /// <summary>The name of the mother. Private.</summary>
    public required string MotherName { get; init; }

    /// <summary>The date of birth. Private.</summary>
    public required DateOnly DateOfBirth { get; init; }

    /// <summary>Why an Approver sent it back. Null when nobody did, or when it was sent again after that.</summary>
    public string? RejectionReason { get; init; }

    /// <summary>The account that created it. Only this person can change the draft, and this person can never approve it.</summary>
    public required Guid CreatedById { get; init; }

    /// <summary>The name of that person.</summary>
    public required string CreatedByName { get; init; }

    /// <summary>When it was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it was last changed. Null when it never was.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>When it was last sent for approval. Null when it never was.</summary>
    public DateTimeOffset? SubmittedAt { get; init; }

    /// <summary>When it was issued. Null until then.</summary>
    public DateTimeOffset? IssuedAt { get; init; }

    /// <summary>The name of the person who approved it. Null until it is issued.</summary>
    public string? ApprovedByName { get; init; }

    /// <summary>The key that signed it. Null until it is issued.</summary>
    public string? KeyId { get; init; }

    /// <summary>The same number as in the `ETag` header. It changes each time the certificate is saved.</summary>
    public required ulong Version { get; init; }
}

/// <summary>A certificate as a list shows it.</summary>
public sealed record CertificateSummary
{
    /// <summary>The id of the certificate, for the addresses of this API.</summary>
    public required Guid Id { get; init; }

    /// <summary>The number on the certificate, for example `DEB-2026-0000001`. Null until it is issued.</summary>
    public string? CertificateNo { get; init; }

    /// <summary>Where it stands.</summary>
    public required CertificateStatus Status { get; init; }

    /// <summary>The name of the exam, for example `SSC 2026`.</summary>
    public required string ExamName { get; init; }

    /// <summary>The roll number.</summary>
    public required string RollNo { get; init; }

    /// <summary>The name of the student.</summary>
    public required string StudentName { get; init; }

    /// <summary>The name of the school or college.</summary>
    public required string InstitutionName { get; init; }

    /// <summary>The result, from 0.00 to 5.00.</summary>
    public required decimal Gpa { get; init; }

    /// <summary>The account that created it. This person can never approve it.</summary>
    public required Guid CreatedById { get; init; }

    /// <summary>The name of that person.</summary>
    public required string CreatedByName { get; init; }

    /// <summary>When it was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it was last sent for approval. Null when it never was.</summary>
    public DateTimeOffset? SubmittedAt { get; init; }
}

public interface ICertificateReader
{
    Task<CertificateDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Newest first; the approval queue (PendingApproval) oldest first, so nothing waits forever.</summary>
    Task<PagedResult<CertificateSummary>> ListAsync(CertificateFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);
}
