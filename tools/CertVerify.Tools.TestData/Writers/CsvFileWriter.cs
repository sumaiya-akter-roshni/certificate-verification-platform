using CertVerify.Application.BulkUploads;
using CsvHelper;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Writers;

public class CsvFileWriter
{
    public void WriteStudents(string filePath, List<StudentRecord> students)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = CsvWriter.Create(writer);

        WriteRows(csv, students, withGpa: true);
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

        WriteRows(csv, students, withGpa: false);
    }

    private static void WriteRows(CsvWriter csv, List<StudentRecord> students, bool withGpa)
    {
        foreach (var heading in UploadColumns.All.Where(column => withGpa || column.Name != UploadColumns.Gpa))
        {
            csv.WriteField(heading.Name);
        }
        csv.EndRecord();

        foreach (var student in students)
        {
            foreach (var (_, value) in StudentColumns.Of(student, withGpa))
            {
                csv.WriteField(value);
            }
            csv.EndRecord();
        }
    }
}
