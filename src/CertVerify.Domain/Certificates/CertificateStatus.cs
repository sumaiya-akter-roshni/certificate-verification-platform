namespace CertVerify.Domain.Certificates;

/// <summary>
/// `Draft`: the Issuer is still writing it. `PendingApproval`: it waits for an Approver. `Issued`: it is numbered, signed and valid.
/// `Revoked`: it was cancelled for good.
/// </summary>
public enum CertificateStatus : short
{
    Draft = 0,
    PendingApproval = 1,
    Issued = 2,
    Revoked = 3,
}
