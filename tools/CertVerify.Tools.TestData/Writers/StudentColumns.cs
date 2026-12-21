using System.Globalization;
using CertVerify.Application.BulkUploads;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Writers;

/// <summary>The value of each upload column for one student, in the order of the template (US-11).</summary>
internal static class StudentColumns
{
    public static IEnumerable<(string Column, string Value)> Of(StudentRecord student, bool withGpa = true) =>
        UploadColumns.All
            .Where(column => withGpa || column.Name != UploadColumns.Gpa)
            .Select(column => (column.Name, Value(student, column.Name)));

    private static string Value(StudentRecord student, string column) => column switch
    {
        UploadColumns.ExamType => student.ExamType,
        UploadColumns.ExamYear => student.PassingYear.ToString(CultureInfo.InvariantCulture),
        UploadColumns.Eiin => student.InstituteEIIN,
        UploadColumns.RollNo => student.RollNo,
        UploadColumns.RegistrationNo => student.RegistrationNo,
        UploadColumns.StudentGroup => student.Group,
        UploadColumns.Gpa => student.GPA.ToString("F2", CultureInfo.InvariantCulture),
        UploadColumns.StudentName => student.StudentName,
        UploadColumns.FatherName => student.FatherName,
        UploadColumns.MotherName => student.MotherName,
        UploadColumns.DateOfBirth => student.DateOfBirth,
        _ => throw new InvalidOperationException($"The test data has no value for the column {column}."),
    };
}
