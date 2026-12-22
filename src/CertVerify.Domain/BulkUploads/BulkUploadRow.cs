using CertVerify.Domain.Certificates;

namespace CertVerify.Domain.BulkUploads;

/// <summary>
/// A row of an uploaded file that passed every check, kept until it is imported as a draft. The file itself is not
/// kept: these rows and <see cref="BulkUploadRowError"/> are all that the import and the preview need.
/// </summary>
public class BulkUploadRow
{
    public Guid BulkUploadId { get; init; }

    /// <summary>The row number in the file, as Excel shows it. The headings are row 1.</summary>
    public int RowNumber { get; init; }

    public Guid ExamId { get; init; }
    public Guid InstitutionId { get; init; }
    public required string RollNo { get; init; }
    public required string RegistrationNo { get; init; }
    public StudentGroup StudentGroup { get; init; }
    public decimal Gpa { get; init; }
    public required string StudentName { get; init; }
    public required string FatherName { get; init; }
    public required string MotherName { get; init; }
    public DateOnly DateOfBirth { get; init; }
}
