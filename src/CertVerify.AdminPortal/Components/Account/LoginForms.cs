using System.ComponentModel.DataAnnotations;

namespace CertVerify.AdminPortal.Components.Account;

public sealed class PasswordForm
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public sealed class CodeForm
{
    public string StepToken { get; set; } = "";

    [Required(ErrorMessage = "Enter the 6-digit code.")]
    [RegularExpression(@"^\s*\d{3}\s?\d{3}\s*$", ErrorMessage = "The code has 6 digits.")]
    public string Code { get; set; } = "";
}
