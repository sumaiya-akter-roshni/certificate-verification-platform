using CertVerify.Domain.Users;
using FluentValidation;

namespace CertVerify.Application.Users;

public sealed class StaffFieldsValidator : AbstractValidator<StaffFields>
{
    public StaffFieldsValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(f => f.FullName)
            .NotEmpty().WithMessage("Enter the name.")
            .MaximumLength(150).WithMessage("The name is too long.");
        // The email is also the user name, and Identity allows only these characters in it.
        RuleFor(f => f.Email)
            .NotEmpty().WithMessage("Enter the email address.")
            .MaximumLength(256).WithMessage("The email address is too long.")
            .Matches(@"^\s*[A-Za-z0-9._+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+\s*$").WithMessage("This is not an email address.");
        RuleFor(f => f.Roles).IsRoles();
    }
}

public sealed class StaffChangeValidator : AbstractValidator<StaffChange>
{
    public StaffChangeValidator() => RuleFor(c => c.Roles).IsRoles().When(c => c.Roles is not null);
}

internal static class RoleRules
{
    public static IRuleBuilderOptions<T, IReadOnlyList<string>?> IsRoles<T>(this IRuleBuilder<T, IReadOnlyList<string>?> rule) => rule
        .Must(roles => roles is { Count: > 0 }).WithMessage("Choose at least one role.")
        .Must(roles => roles is null || roles.All(StaffRoles.All.Contains)).WithMessage($"A role is one of {string.Join(", ", StaffRoles.All)}.");
}
