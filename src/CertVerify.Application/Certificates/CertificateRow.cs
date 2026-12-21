using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;

namespace CertVerify.Application.Certificates;

/// <summary>A certificate joined with the rows it points to: what the staff DTOs are mapped from.</summary>
public sealed class CertificateRow
{
    public required Certificate Certificate { get; init; }
    public required Exam Exam { get; init; }
    public required Institution Institution { get; init; }
    public required string CreatedByName { get; init; }
    public string? ApprovedByName { get; init; }
    public string? KeyId { get; init; }
}
