
using System.Globalization;
using CsvHelper;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Writers;

public class CsvFileWriter
{
    public void WriteStudents(string filePath, List<StudentRecord> students)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = CsvWriter.Create(writer);

        WriteStudentHeader(csv);

        foreach (var student in students)
        {
            WriteStudentRow(csv, student);
        }
    }

    public void WriteInstitutions(string filePath, List<Institution> institutions)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = CsvWriter.Create(writer);

        csv.WriteField("EIIN");
        csv.WriteField("Name");
        csv.WriteField("District");
        csv.EndRecord();

        foreach (var institution in institutions)
        {
            csv.WriteField(institution.EIIN);
            csv.WriteField(institution.Name);
            csv.WriteField(institution.District);
            csv.EndRecord();
        }
    }

    public void WriteExpectations(string filePath, List<ErrorExpectation> expectations)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = CsvWriter.Create(writer);

        csv.WriteField("RowNumber");
        csv.WriteField("Column");
        csv.WriteField("Mistake");
        csv.EndRecord();

        foreach (var item in expectations)
        {
            csv.WriteField(item.RowNumber);
            csv.WriteField(item.Column);
            csv.WriteField(item.Mistake);
            csv.EndRecord();
        }
    }

    public void WriteStudentsWithoutGPA(string filePath, List<StudentRecord> students)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = CsvWriter.Create(writer);

        csv.WriteField("ExamType");
        csv.WriteField("PassingYear");
        csv.WriteField("RollNo");
        csv.WriteField("RegistrationNo");
        csv.WriteField("StudentName");
        csv.WriteField("FatherName");
        csv.WriteField("MotherName");
        csv.WriteField("DateOfBirth");
        csv.WriteField("Group");
        csv.WriteField("InstituteEIIN");
        csv.EndRecord();

        foreach (var student in students)
        {
            WriteStudentFieldsWithoutGPA(csv, student);
            csv.EndRecord();
        }
    }

    private static void WriteStudentHeader(CsvWriter csv)
    {
        csv.WriteField("ExamType");
        csv.WriteField("PassingYear");
        csv.WriteField("RollNo");
        csv.WriteField("RegistrationNo");
        csv.WriteField("StudentName");
        csv.WriteField("FatherName");
        csv.WriteField("MotherName");
        csv.WriteField("DateOfBirth");
        csv.WriteField("Group");
        csv.WriteField("InstituteEIIN");
        csv.WriteField("GPA");
        csv.EndRecord();
    }

    private static void WriteStudentRow(CsvWriter csv, StudentRecord student)
    {
        WriteStudentFieldsWithoutGPA(csv, student);
        csv.WriteField(student.GPA.ToString("F2", CultureInfo.InvariantCulture));
        csv.EndRecord();
    }

    private static void WriteStudentFieldsWithoutGPA(CsvWriter csv, StudentRecord student)
    {
        csv.WriteField(student.ExamType);
        csv.WriteField(student.PassingYear);
        csv.WriteField(student.RollNo);
        csv.WriteField(student.RegistrationNo);
        csv.WriteField(student.StudentName);
        csv.WriteField(student.FatherName);
        csv.WriteField(student.MotherName);
        csv.WriteField(student.DateOfBirth);
        csv.WriteField(student.Group);
        csv.WriteField(student.InstituteEIIN);
    }
}
