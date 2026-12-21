namespace CertVerify.Domain.Certificates;

/// <summary>
/// One result for one student in one exam. Student data is a snapshot stored here,
/// so editing anything else later can never change an issued certificate.
/// </summary>
public class Certificate
{
    public Guid Id { get; set; }

    /// <summary>DEB-YYYY-NNNNNNN. Set when the certificate is approved.</summary>
    public string? CertificateNo { get; set; }

    /// <summary>Random token used in the QR short link.</summary>
    public string? VerificationToken { get; set; }

    public Guid ExamId { get; set; }
    public Guid InstitutionId { get; set; }
    public required string RollNo { get; set; }
    public required string RegistrationNo { get; set; }
    public required string StudentName { get; set; }

    // Private fields: never returned by the public verification API.
    public required string FatherName { get; set; }
    public required string MotherName { get; set; }
    public DateOnly DateOfBirth { get; set; }

    public StudentGroup StudentGroup { get; set; }
    public decimal Gpa { get; set; }
    public CertificateStatus Status { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? BulkUploadId { get; set; }

    public Guid CreatedById { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }

    /// <summary>The checker. The database refuses the same person as <see cref="CreatedById"/>.</summary>
    public Guid? ApprovedById { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }

    // Signature data: empty until approval, then never changed.
    public byte[]? PrivateSalt { get; set; }
    public byte[]? CanonicalHash { get; set; }
    public byte[]? Signature { get; set; }
    public Guid? SigningKeyId { get; set; }

    /// <summary>Changes with every save (SQL Server rowversion), so nobody overwrites a newer version.</summary>
    public ulong RowVersion { get; set; }
}
