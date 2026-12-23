using CertVerify.Domain.BulkUploads;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.BulkUploads;

/// <summary>An uploaded file and its counts.</summary>
/// <param name="Id">The id of the upload.</param>
/// <param name="FileName">The name of the file.</param>
/// <param name="Status">Where it stands.</param>
/// <param name="TotalRows">How many rows the file has. The headings and empty rows do not count.</param>
/// <param name="ValidRows">How many of them can become drafts.</param>
/// <param name="InvalidRows">How many of them have a mistake.</param>
/// <param name="ImportedRows">How many have become drafts so far.</param>
/// <param name="SkippedRows">How many valid rows the import left out, because something changed after the upload.</param>
/// <param name="UploadedAt">When it was uploaded.</param>
/// <param name="CompletedAt">When the import was finished. Null until then.</param>
/// <param name="UploadedById">The account that uploaded it. Only this person can import it and send its drafts.</param>
/// <param name="UploadedBy">The name of that person.</param>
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

/// <summary>A valid row of the file: a draft to be.</summary>
/// <param name="RowNumber">The number of the row in the sheet. The headings are row 1.</param>
/// <param name="Exam">The name of the exam, for example `SSC 2026`.</param>
/// <param name="Eiin">The 6-digit number of the school or college.</param>
/// <param name="Institution">The name of the school or college.</param>
/// <param name="RollNo">The roll number.</param>
/// <param name="RegistrationNo">The registration number.</param>
/// <param name="StudentGroup">The group the student was in.</param>
/// <param name="Gpa">The result, from 0.00 to 5.00.</param>
/// <param name="StudentName">The name of the student.</param>
/// <param name="FatherName">The name of the father.</param>
/// <param name="MotherName">The name of the mother.</param>
/// <param name="DateOfBirth">The date of birth.</param>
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
