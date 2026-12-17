namespace CertVerify.Domain.VerificationLogs;

/// <summary>The result shown to the verifier, in the order it is checked: Invalid, Tampered, Revoked, Authentic.</summary>
public enum VerificationResult : short
{
    Authentic = 1,
    Revoked = 2,
    Invalid = 3,
    Tampered = 4,
}
