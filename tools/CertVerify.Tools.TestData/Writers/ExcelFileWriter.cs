
using CertVerify.Application.BulkUploads;
using ClosedXML.Excel;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Writers;

public class ExcelFileWriter
{
    public void WriteStudents(string filePath, List<StudentRecord> students)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Students");

        var columns = UploadColumns.All;
        for (int column = 0; column < columns.Count; column++)
        {
            worksheet.Cell(1, column + 1).Value = columns[column].Name;
        }

        for (int i = 0; i < students.Count; i++)
        {
            int column = 1;
            foreach (var (name, value) in StudentColumns.Of(students[i]))
            {
                var cell = worksheet.Cell(i + 2, column++);
                // The year and the GPA as numbers, the way a person types them; everything else as text.
                if (name == UploadColumns.Gpa)
                {
                    cell.Value = students[i].GPA;
                    cell.Style.NumberFormat.Format = "0.00";
                }
                else if (name == UploadColumns.ExamYear)
                {
                    cell.Value = students[i].PassingYear;
                }
                else
                {
                    cell.Value = value;
                }
            }
        }

        worksheet.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }
}
