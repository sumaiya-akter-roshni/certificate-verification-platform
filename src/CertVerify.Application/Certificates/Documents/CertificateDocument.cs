namespace CertVerify.Application.Certificates.Documents;

/// <summary>What the digital certificate PDF shows, plus the text of its QR.</summary>
public sealed record CertificateDocument(
    string CertificateNo,
    string StudentName,
    string FatherName,
    string MotherName,
    DateOnly DateOfBirth,
    string Exam,
    string Group,
    string RollNo,
    string RegistrationNo,
    string InstitutionName,
    string InstitutionEiin,
    string Gpa,
    DateOnly IssueDate,
    string KeyId,
    string VerifyUrl,
    string QrContent);

/// <summary>Draws QR codes as PNG.</summary>
public interface IQrCodeImages
{
    /// <summary>A PNG at least <paramref name="minSize"/> pixels wide and high, error correction level M.</summary>
    byte[] Png(string content, int minSize);
}

/// <summary>Draws the digital certificate as a one-page PDF.</summary>
public interface ICertificatePdf
{
    byte[] Render(CertificateDocument document, byte[] qrPng);
}
