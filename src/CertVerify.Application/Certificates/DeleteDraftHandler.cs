using CertVerify.Application.Auditing;
using CertVerify.Application.Common;

namespace CertVerify.Application.Certificates;

/// <summary>US-04: the creator deletes a draft. Only while Draft.</summary>
public sealed class DeleteDraftHandler(ICertificateRepository certificates, IAuditLog audit, ICurrentUser currentUser)
{
    public async Task<DraftResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Deleting a draft needs a logged-in user.");

        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (DraftChecks.CannotChange(certificate, userId) is { } refused)
        {
            return refused;
        }

        certificates.Remove(certificate!);
        try
        {
            await audit.WriteAsync(
                new AuditEntry(AuditActions.Delete, AuditEntities.Certificate, id.ToString(), new { examId = certificate!.ExamId, rollNo = certificate.RollNo, studentName = certificate.StudentName }),
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return DraftResult.VersionMismatch;
        }

        return new DraftResult(DraftStatus.Done, id);
    }
}
