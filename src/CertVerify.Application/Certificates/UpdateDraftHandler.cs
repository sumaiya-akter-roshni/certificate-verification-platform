using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>US-04: the creator edits a draft. Only while Draft; every edit goes to the audit log with what changed.</summary>
public sealed class UpdateDraftHandler(
    DraftChecks checks,
    ICertificateRepository certificates,
    IAuditLog audit,
    ICurrentUser currentUser,
    IMapper mapper,
    TimeProvider clock)
{
    /// <param name="expectedVersion">The version the user opened (the ETag sent back in If-Match).</param>
    public async Task<DraftResult> HandleAsync(Guid id, ulong expectedVersion, DraftFields fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Editing a draft needs a logged-in user.");

        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (DraftChecks.CannotChange(certificate, userId) is { } refused)
        {
            return refused;
        }
        if (certificate!.RowVersion != expectedVersion)
        {
            return DraftResult.VersionMismatch;
        }

        var (exam, failure) = await checks.RunAsync(fields, id, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        var before = Snapshot(certificate);
        mapper.Map(fields, certificate);
        var changes = Changes(before, Snapshot(certificate));
        if (changes.Count == 0)
        {
            return new DraftResult(DraftStatus.Done, id, certificate.RowVersion);
        }

        certificate.UpdatedAt = clock.GetUtcNow();
        try
        {
            await audit.WriteAsync(new AuditEntry(AuditActions.Update, AuditEntities.Certificate, id.ToString(), new { changes }), cancellationToken);
        }
        catch (UniqueConstraintException e) when (e.ConstraintName == DraftChecks.DuplicateRollConstraint)
        {
            return DraftChecks.Duplicate(exam!, certificate.RollNo);
        }
        catch (ConcurrencyConflictException)
        {
            return DraftResult.VersionMismatch;
        }

        return new DraftResult(DraftStatus.Done, id, certificate.RowVersion);
    }

    private static Dictionary<string, string> Snapshot(Certificate c) => new()
    {
        ["examId"] = c.ExamId.ToString(),
        ["institutionId"] = c.InstitutionId.ToString(),
        ["rollNo"] = c.RollNo,
        ["registrationNo"] = c.RegistrationNo,
        ["studentGroup"] = c.StudentGroup.ToString(),
        ["gpa"] = c.Gpa.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
        ["studentName"] = c.StudentName,
        ["fatherName"] = c.FatherName,
        ["motherName"] = c.MotherName,
        ["dateOfBirth"] = c.DateOfBirth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
    };

    // The audit log keeps rows forever, so it says that these changed, but never holds their values.
    private static readonly string[] PrivateFields = ["registrationNo", "fatherName", "motherName", "dateOfBirth"];

    /// <summary>Field → { from, to } for every field that changed; for a private field, only that it changed.</summary>
    private static Dictionary<string, object> Changes(Dictionary<string, string> before, Dictionary<string, string> after) =>
        before.Where(field => field.Value != after[field.Key])
              .ToDictionary(field => field.Key, field => PrivateFields.Contains(field.Key) ? "changed" : (object)new { from = field.Value, to = after[field.Key] });
}
