namespace CertVerify.Infrastructure.Identity;

/// <summary>Settings for the tokens the API gives out. Section "Jwt" in configuration.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "certverify";
    public string Audience { get; set; } = "certverify-api";

    /// <summary>HMAC key, at least 32 bytes. Kept in user-secrets or an environment variable, never in the repo.</summary>
    public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
    public int StepTokenMinutes { get; set; } = 5;

    public bool HasValidSigningKey() => System.Text.Encoding.UTF8.GetByteCount(SigningKey) >= MinimumKeyBytes;
}
