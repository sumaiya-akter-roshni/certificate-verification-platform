namespace CertVerify.Domain.VerificationLogs;

/// <summary>How somebody checked a certificate: with the `Qr`, with the certificate number (`CertificateNo`), or with exam, year and roll (`RollSearch`).</summary>
public enum VerificationMethod : short
{
    Qr = 1,
    CertificateNo = 2,
    RollSearch = 3,
}
