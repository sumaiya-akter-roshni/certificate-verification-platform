namespace CertVerify.Domain.Signing;

/// <summary>
/// `Active`: it signs new certificates; only one key does. `Retired`: it signs nothing new, but its certificates stay valid.
/// `Compromised`: it is not trusted any more, so all its certificates show `Tampered`.
/// </summary>
public enum SigningKeyStatus : short
{
    Active = 0,
    Retired = 1,
    Compromised = 2,
}
