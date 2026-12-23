namespace CertVerify.Domain.VerificationLogs;

/// <summary>
/// The result of a check. `Authentic`: genuine and valid. `Revoked`: genuine, but the Board has cancelled it.
/// `Invalid`: the Board has no such certificate, or a number was typed wrong. `Tampered`: something was changed after signing.
/// </summary>
/// <remarks>They are checked in this order: Invalid, Tampered, Revoked, Authentic.</remarks>
public enum VerificationResult : short
{
    Authentic = 1,
    Revoked = 2,
    Invalid = 3,
    Tampered = 4,
}
