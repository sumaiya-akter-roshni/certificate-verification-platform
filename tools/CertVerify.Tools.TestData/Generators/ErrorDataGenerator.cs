using CertVerify.Application.BulkUploads;

using CertVerify.Tools.TestData.Models;

namespace CertVerify.Tools.TestData.Generators;

public class ErrorDataGenerator
{
    public List<StudentRecord> GenerateErrors(
        List<StudentRecord> validStudents,
        List<ErrorExpectation> expectations)
    {
        var errors = new List<StudentRecord>();

        // 10 rows with invalid GPA
        for (int i = 0; i < 10; i++)
        {
            var student = Copy(validStudents[i]);
            student.GPA = 5.50m;
            errors.Add(student);

            expectations.Add(new ErrorExpectation
            {
                RowNumber = errors.Count + 1,
                Column = UploadColumns.Gpa,
                Mistake = "GPA exceeds maximum value: 5.50"
            });
        }

        // 10 rows with duplicate roll numbers
        for (int i = 0; i < 10; i++)
        {
            var student = Copy(validStudents[i + 10]);
            student.RollNo = validStudents[i].RollNo;
            student.ExamType = validStudents[i].ExamType;
            student.PassingYear = validStudents[i].PassingYear;
            errors.Add(student);

            expectations.Add(new ErrorExpectation
            {
                RowNumber = errors.Count + 1,
                Column = UploadColumns.RollNo,
                Mistake = "Duplicate roll number"
            });
        }

        // 10 rows with empty student names
        for (int i = 0; i < 10; i++)
        {
            var student = Copy(validStudents[i + 20]);
            student.StudentName = "";
            errors.Add(student);

            expectations.Add(new ErrorExpectation
            {
                RowNumber = errors.Count + 1,
                Column = UploadColumns.StudentName,
                Mistake = "StudentName is empty"
            });
        }

        // 10 rows with invalid dates
        for (int i = 0; i < 10; i++)
        {
            var student = Copy(validStudents[i + 30]);
            student.DateOfBirth = "2009-13-40";
            errors.Add(student);

            expectations.Add(new ErrorExpectation
            {
                RowNumber = errors.Count + 1,
                Column = UploadColumns.DateOfBirth,
                Mistake = "Invalid date"
            });
        }

        // 10 rows with invalid EIIN
        for (int i = 0; i < 10; i++)
        {
            var student = Copy(validStudents[i + 40]);
            student.InstituteEIIN = "999999";
            errors.Add(student);

            expectations.Add(new ErrorExpectation
            {
                RowNumber = errors.Count + 1,
                Column = UploadColumns.Eiin,
                Mistake = "Invalid EIIN"
            });
        }

        return errors;
    }

    private static StudentRecord Copy(StudentRecord source)
    {
        return new StudentRecord
        {
            ExamType = source.ExamType,
            PassingYear = source.PassingYear,
            RollNo = source.RollNo,
            RegistrationNo = source.RegistrationNo,
            StudentName = source.StudentName,
            FatherName = source.FatherName,
            MotherName = source.MotherName,
            DateOfBirth = source.DateOfBirth,
            Group = source.Group,
            InstituteEIIN = source.InstituteEIIN,
            GPA = source.GPA
        };
    }
}
