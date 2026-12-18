namespace CertVerify.Application.PublicVerify;

/// <summary>
/// <see cref="IpHashKey"/> is a secret (user-secrets or environment). Verification logs store
/// HMAC-SHA256(key, IP), never the IP; without a key no IP hash is stored at all.
/// </summary>
public sealed class PublicVerifyOptions
{
    public const string SectionName = "Verification";

    public string? IpHashKey { get; set; }
}
