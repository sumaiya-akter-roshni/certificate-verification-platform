namespace CertVerify.Application.Certificates.Documents;

/// <summary>Where the public verify site lives. The QR link is {PublicBaseUrl}/v/{token}#{JWS}.</summary>
public sealed class VerificationLinkOptions
{
    public const string SectionName = "Verification";

    public string PublicBaseUrl { get; set; } = "https://verify.example";
}
