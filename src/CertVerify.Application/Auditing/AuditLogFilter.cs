using FluentValidation;

namespace CertVerify.Application.Auditing;

/// <summary>Which audit entries to show. Every part is optional; all given parts must match.</summary>
/// <param name="User">Part of a name or email.</param>
/// <param name="Action">One of <see cref="AuditActions"/>.</param>
/// <param name="From">First day, in Bangladesh time.</param>
/// <param name="To">Last day, in Bangladesh time.</param>
/// <param name="CertificateNo">Only entries about this certificate.</param>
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
