using CertVerify.AdminPortal.Api;
using Microsoft.AspNetCore.Components.Forms;

namespace CertVerify.AdminPortal.Components.Pages.Certificates;

/// <summary>The draft form's fields. The API checks every rule, so messages always match the server.</summary>
public sealed class DraftForm
{
    public const string SubmitAction = "submit";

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

    /// <summary>The ETag of the version being edited; empty for a new draft.</summary>
    public string? Version { get; set; }

    /// <summary>Set by the button that was pressed: <see cref="SubmitAction"/> means "save and send for approval".</summary>
    public string? Action { get; set; }

    public bool WantsSubmit => Action == SubmitAction;

    public static DraftForm From(CertificateView view) => new()
    {
        ExamId = view.ExamId,
        InstitutionId = view.InstitutionId,
        StudentGroup = view.StudentGroup,
        RollNo = view.RollNo,
        RegistrationNo = view.RegistrationNo,
        Gpa = view.Gpa,
        StudentName = view.StudentName,
        FatherName = view.FatherName,
        MotherName = view.MotherName,
        DateOfBirth = view.DateOfBirth,
        Version = view.ETag,
    };

    public DraftRequest ToRequest() =>
        new(ExamId, InstitutionId, RollNo, RegistrationNo, StudentGroup, Gpa, StudentName, FatherName, MotherName, DateOfBirth);

    /// <summary>Puts the API's messages next to their fields; returns the message that belongs to no field, if any.</summary>
    public static string? ShowErrors(SaveResult result, EditContext context, ValidationMessageStore messages)
    {
        string? general = null;
        if (result.IsDuplicateRoll)
        {
            messages.Add(context.Field(nameof(RollNo)), result.Message!);
        }
        else if (result.FieldErrors.Count > 0)
        {
            foreach (var (field, fieldMessages) in result.FieldErrors)
            {
                messages.Add(context.Field(char.ToUpperInvariant(field[0]) + field[1..]), fieldMessages);
            }
        }
        else
        {
            general = result.Message;
        }

        context.NotifyValidationStateChanged();
        return general;
    }
}
