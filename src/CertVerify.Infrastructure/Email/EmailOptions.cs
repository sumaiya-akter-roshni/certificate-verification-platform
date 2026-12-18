namespace CertVerify.Infrastructure.Email;

/// <summary>The SMTP server. Username and password come from user-secrets or environment variables.</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Empty means email is off: messages are only logged.</summary>
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    /// <summary>On by default. Turn it off only for a local test mail server.</summary>
    public bool RequireTls { get; set; } = true;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string From { get; set; } = "no-reply@verify.example";
}
