using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class IssuedRecordReader(CertVerifyDbContext db, IMasterDataReader masterData) : IIssuedRecordReader
{
    public async Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        await CompleteAsync(await db.Certificates.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken), cancellationToken);

    public async Task<IssuedRecord?> FindByTokenAsync(string token, CancellationToken cancellationToken = default) =>
        await CompleteAsync(await db.Certificates.AsNoTracking().SingleOrDefaultAsync(c => c.VerificationToken == token, cancellationToken), cancellationToken);

    public async Task<IssuedRecord?> FindByNumberAsync(string certificateNo, CancellationToken cancellationToken = default) =>
        await CompleteAsync(await db.Certificates.AsNoTracking().SingleOrDefaultAsync(c => c.CertificateNo == certificateNo, cancellationToken), cancellationToken);

    public async Task<IssuedRecord?> FindByRollAsync(ExamType examType, short year, string rollNo, CancellationToken cancellationToken = default)
    {
        var certificate = await db.Certificates.AsNoTracking()
            .Where(c => c.RollNo == rollNo && db.Exams.Any(e => e.Id == c.ExamId && e.Type == examType && e.Year == year))
            .SingleOrDefaultAsync(cancellationToken);
        return await CompleteAsync(certificate, cancellationToken);
    }

    private async Task<IssuedRecord?> CompleteAsync(Certificate? certificate, CancellationToken cancellationToken)
    {
        if (certificate is null)
        {
            return null;
        }

        var exam = await masterData.FindExamAsync(certificate.ExamId, cancellationToken)
            ?? throw new InvalidOperationException($"Exam {certificate.ExamId} of certificate {certificate.Id} is missing.");
        var institution = await masterData.FindInstitutionAsync(certificate.InstitutionId, cancellationToken)
            ?? throw new InvalidOperationException($"Institution {certificate.InstitutionId} of certificate {certificate.Id} is missing.");
        var kid = certificate.SigningKeyId is { } keyId
            ? await db.SigningKeys.AsNoTracking().Where(k => k.Id == keyId).Select(k => k.Kid).SingleAsync(cancellationToken)
            : null;
        var revokedAt = certificate.Status == CertificateStatus.Revoked
            ? await db.Revocations.AsNoTracking().Where(r => r.CertificateId == certificate.Id).Select(r => (DateTimeOffset?)r.RevokedAt).FirstOrDefaultAsync(cancellationToken)
            : null;

        return new IssuedRecord(certificate, exam, institution, kid, revokedAt);
    }
}
