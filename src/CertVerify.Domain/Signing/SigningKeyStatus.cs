namespace CertVerify.Domain.Signing;

public enum SigningKeyStatus : short
{
    Active = 0,
    Retired = 1,
    Compromised = 2,
}
