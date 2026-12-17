namespace CertVerify.Domain.Exams;

/// <summary>One exam in one year, for example SSC 2025.</summary>
public class Exam
{
    public Guid Id { get; set; }
    public ExamType Type { get; set; }
    public short Year { get; set; }
    public required string DisplayName { get; set; }
}
