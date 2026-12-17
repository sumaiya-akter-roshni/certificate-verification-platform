namespace CertVerify.Domain.Certificates;

public enum CertificateStatus : short
{
    Draft = 0,
    PendingApproval = 1,
    Issued = 2,
    Revoked = 3,
}
