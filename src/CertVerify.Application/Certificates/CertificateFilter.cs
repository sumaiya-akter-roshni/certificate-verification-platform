using CertVerify.Domain.Certificates;
using FluentValidation;

namespace CertVerify.Application.Certificates;

/// <summary>Which certificates to list (US-08). Every part is optional; all given parts must match.</summary>
/// <param name="Search">Part of the number or the student's name, or the start of the roll or registration number.</param>
/// <param name="BulkUploadId">Only the certificates made from this upload (US-14: the rows of one batch).</param>
public sealed record CertificateFilter(
    CertificateStatus? Status = null, string? Search = null, Guid? ExamId = null, int? Year = null, Guid? InstitutionId = null, Guid? BulkUploadId = null);

public sealed class CertificateFilterValidator : AbstractValidator<CertificateFilter>
{
    private const int LongestName = 150;

    public CertificateFilterValidator() =>
        RuleFor(f => f.Search).MaximumLength(LongestName).WithMessage($"Search for at most {LongestName} characters.");
}
