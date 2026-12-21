using CertVerify.Application.Certificates;
using CertVerify.Application.MasterData;
using ExamTypes = CertVerify.Domain.Exams.ExamType;
using Groups = CertVerify.Domain.Certificates.StudentGroup;

namespace CertVerify.Application.BulkUploads;

/// <summary>
/// One column of an upload file. <paramref name="IsText"/>: Excel must keep the value as typed, or it drops leading
/// zeros and writes a long registration number as 2.12E+09.
/// </summary>
public sealed record UploadColumn(string Name, string Rule, string Example, bool IsText = false);

/// <summary>
/// The columns of a bulk upload (US-11 to US-13), in the order of the template. An upload finds them by their
/// heading, so renaming one breaks the files people have already filled in.
/// </summary>
public static class UploadColumns
{
    public const string ExamType = "ExamType";
    public const string ExamYear = "ExamYear";
    public const string Eiin = "EIIN";
    public const string RollNo = "RollNo";
    public const string RegistrationNo = "RegistrationNo";
    public const string StudentGroup = "StudentGroup";
    public const string Gpa = "GPA";
    public const string StudentName = "StudentName";
    public const string FatherName = "FatherName";
    public const string MotherName = "MotherName";
    public const string DateOfBirth = "DateOfBirth";

    private static readonly string NameRule = $"Up to {DraftFieldsValidator.NameMaxLength} characters.";

    public static IReadOnlyList<UploadColumn> All { get; } =
    [
        new(ExamType, $"{OneOf(Enum.GetNames<ExamTypes>().Select(type => type.ToUpperInvariant()))}.", "SSC"),
        new(ExamYear, "The year of the exam. The exam must be listed under Exams and institutes, where a Super Admin adds it.", "2026"),
        new(Eiin, $"The {InstitutionFieldsValidator.EiinLength}-digit EIIN of the institute. It must be listed under Exams and institutes, where a Super Admin adds it.", "100417", IsText: true),
        new(RollNo, $"Digits only, up to {DraftFieldsValidator.IdMaxDigits}. A roll number appears once in an exam.", "104520", IsText: true),
        new(RegistrationNo, $"Digits only, up to {DraftFieldsValidator.IdMaxDigits}.", "2122334455", IsText: true),
        new(StudentGroup, $"{OneOf(Enum.GetNames<Groups>())}.", "Science"),
        new(Gpa, FormattableString.Invariant($"From {DraftFieldsValidator.MinGpa:0.00} to {DraftFieldsValidator.MaxGpa:0.00}, with at most 2 decimal places."), "4.83"),
        new(StudentName, NameRule, "Nusrat Jahan"),
        new(FatherName, NameRule, "Abdul Karim"),
        new(MotherName, NameRule, "Salma Begum"),
        new(DateOfBirth, $"Year-month-day, at least {DraftFieldsValidator.MinimumAgeAtExam} years before today.", "2010-05-14", IsText: true),
    ];

    /// <summary>"A, B or C".</summary>
    /// <summary>"A", "A or B", "A, B or C".</summary>
    internal static string OneOf(IEnumerable<string> names) => List(names, "or");

    /// <summary>"A", "A and B", "A, B and C".</summary>
    internal static string AllOf(IEnumerable<string> names) => List(names, "and");

    private static string List(IEnumerable<string> names, string conjunction)
    {
        var list = names.ToList();
        return list.Count == 1 ? list[0] : $"{string.Join(", ", list[..^1])} {conjunction} {list[^1]}";
    }
}
