
namespace CertVerify.Tools.TestData.Models;

public class StudentRecord
{
    public required string ExamType { get; set; }
    public int PassingYear { get; set; }
    public required string RollNo { get; set; }
    public required string RegistrationNo { get; set; }
    public required string StudentName { get; set; }
    public required string FatherName { get; set; }
    public required string MotherName { get; set; }
    public required string DateOfBirth { get; set; }
    public required string Group { get; set; }
    public required string InstituteEIIN { get; set; }
    public decimal GPA { get; set; }
}
