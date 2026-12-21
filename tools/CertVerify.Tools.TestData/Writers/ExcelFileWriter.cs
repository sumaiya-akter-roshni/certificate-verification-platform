
using ClosedXML.Excel;
using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Writers;

public class ExcelFileWriter
{
    public void WriteStudents(string filePath, List<StudentRecord> students)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Students");

        string[] headers =
        {
            "ExamType", "PassingYear", "RollNo", "RegistrationNo",
            "StudentName", "FatherName", "MotherName", "DateOfBirth",
            "Group", "InstituteEIIN", "GPA"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cell(1, i + 1).Value = headers[i];
        }

        for (int i = 0; i < students.Count; i++)
        {
            var student = students[i];
            int row = i + 2;

            worksheet.Cell(row, 1).Value = student.ExamType;
            worksheet.Cell(row, 2).Value = student.PassingYear;
            worksheet.Cell(row, 3).Value = student.RollNo;
            worksheet.Cell(row, 4).Value = student.RegistrationNo;
            worksheet.Cell(row, 5).Value = student.StudentName;
            worksheet.Cell(row, 6).Value = student.FatherName;
            worksheet.Cell(row, 7).Value = student.MotherName;
            worksheet.Cell(row, 8).Value = student.DateOfBirth;
            worksheet.Cell(row, 9).Value = student.Group;
            worksheet.Cell(row, 10).Value = student.InstituteEIIN;
            worksheet.Cell(row, 11).Value = student.GPA;
            worksheet.Cell(row, 11).Style.NumberFormat.Format = "0.00";
        }

        worksheet.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }
}
