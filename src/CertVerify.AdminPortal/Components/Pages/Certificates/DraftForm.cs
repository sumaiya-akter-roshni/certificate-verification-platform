namespace CertVerify.AdminPortal.Components.Pages.Certificates;

/// <summary>The draft form's fields. The API checks every rule, so messages always match the server.</summary>
public sealed class DraftForm
{
    public Guid? ExamId { get; set; }
    public Guid? InstitutionId { get; set; }
    public string? StudentGroup { get; set; }
    public string? RollNo { get; set; }
    public string? RegistrationNo { get; set; }
    public decimal? Gpa { get; set; }
    public string? StudentName { get; set; }
    public string? FatherName { get; set; }
    public string? MotherName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
}
