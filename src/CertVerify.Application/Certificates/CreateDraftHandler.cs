using AutoMapper;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>US-03: an Issuer saves a new certificate as Draft.</summary>
public sealed class CreateDraftHandler(
    DraftChecks checks,
    ICertificateRepository certificates,
    IAuditLog audit,
    ICurrentUser currentUser,
    IMapper mapper,
    TimeProvider clock)
{
    public async Task<DraftResult> HandleAsync(DraftFields fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Creating a draft needs a logged-in user.");

        var (exam, failure) = await checks.RunAsync(fields, existingId: null, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        var certificate = new Certificate
        {
            Id = Guid.NewGuid(),
            RollNo = "",
            RegistrationNo = "",
            StudentName = "",
            FatherName = "",
            MotherName = "",
            Status = CertificateStatus.Draft,
            CreatedById = userId,
            CreatedAt = clock.GetUtcNow(),
        };
        mapper.Map(fields, certificate);
        certificates.Add(certificate);

        try
        {
            await audit.WriteAsync(
                new AuditEntry(AuditActions.Create, AuditEntities.Certificate, certificate.Id.ToString(), new { exam = exam!.DisplayName, rollNo = certificate.RollNo }),
                cancellationToken);
        }
        catch (UniqueConstraintException e) when (e.ConstraintName == DraftChecks.DuplicateRollConstraint)
        {
            // Someone saved the same roll between our check and our save.
            return DraftChecks.Duplicate(exam!, certificate.RollNo);
        }

        return new DraftResult(DraftStatus.Done, certificate.Id, certificate.RowVersion);
    }
}
