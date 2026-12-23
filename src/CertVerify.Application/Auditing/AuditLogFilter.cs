using FluentValidation;

namespace CertVerify.Application.Auditing;

/// <summary>Which audit entries to show. Every part is optional; all given parts must match.</summary>
/// <param name="User">Part of the name or the email address of the person.</param>
/// <param name="Action">What was done, one of: `Login`, `LoginFailed`, `Logout`, `TwoFactorEnabled`, `RefreshTokenReused`, `Create`, `Update`, `Delete`, `Submit`, `Approve`, `Reject`, `Revoke`, `Download`, `BulkUpload`, `Import`, `ImportCompleted`, `ApproveBatch`, `ApproveBatchCompleted`, `ApproveBatchFailed`, `LedgerCheck`, `KeyRotation`, `Export`.</param>
/// <param name="From">The first day, in Bangladesh time, for example 2026-12-01. Not before 2000-01-01.</param>
/// <param name="To">The last day, in Bangladesh time, for example 2026-12-31. It counts too.</param>
/// <param name="CertificateNo">Only entries about this certificate. The whole number, for example `DEB-2026-0000001`.</param>
public sealed record AuditLogFilter(string? User, string? Action, DateOnly? From, DateOnly? To, string? CertificateNo);

public sealed class AuditLogFilterValidator : AbstractValidator<AuditLogFilter>
{
    private static readonly DateOnly FirstDay = new(2000, 1, 1);

    public AuditLogFilterValidator()
    {
        RuleFor(f => f.User).MaximumLength(256).WithMessage("The name or email is too long.");
        RuleFor(f => f.CertificateNo).MaximumLength(30).WithMessage("The certificate number is too long.");
        RuleFor(f => f.Action)
            .Must(action => string.IsNullOrWhiteSpace(action) || AuditActions.All.Contains(action.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Action must be one of {string.Join(", ", AuditActions.All)}.");
        RuleFor(f => f.From).GreaterThanOrEqualTo(FirstDay).WithMessage("The first day is too long ago.");
        RuleFor(f => f.To).GreaterThanOrEqualTo(f => f.From).When(f => f.From is not null && f.To is not null)
            .WithMessage("The last day cannot be before the first day.");
    }
}
