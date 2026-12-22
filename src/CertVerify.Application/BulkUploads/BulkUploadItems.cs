using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.BulkUploads;

/// <summary>
/// One upload and its counts. <see cref="UploadedBy"/> is the full name of the Issuer. While it is imported,
/// <see cref="ImportedRows"/> and <see cref="SkippedRows"/> grow to <see cref="ValidRows"/> together.
/// </summary>
public sealed record BulkUploadSummary(
    Guid Id,
    string FileName,
    BulkUploadStatus Status,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int ImportedRows,
    int SkippedRows,
    DateTimeOffset UploadedAt,
    DateTimeOffset? CompletedAt,
    Guid UploadedById,
    string? UploadedBy);

/// <summary>A valid row as the preview shows it, with the names of its exam and institute.</summary>
public sealed record PreviewRow(
    int RowNumber,
    string Exam,
    string Eiin,
    string Institution,
    string RollNo,
    string RegistrationNo,
    StudentGroup StudentGroup,
    decimal Gpa,
    string StudentName,
    string FatherName,
    string MotherName,
    DateOnly DateOfBirth);
