using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.MasterData;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class IssuedRecordReader(CertVerifyDbContext db, IMasterDataReader masterData) : IIssuedRecordReader
{
    public async Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var certificate = await db.Certificates.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (certificate is null)
        {
            return null;
        }

        var exam = await masterData.FindExamAsync(certificate.ExamId, cancellationToken)
            ?? throw new InvalidOperationException($"Exam {certificate.ExamId} of certificate {id} is missing.");
        var institution = await masterData.FindInstitutionAsync(certificate.InstitutionId, cancellationToken)
            ?? throw new InvalidOperationException($"Institution {certificate.InstitutionId} of certificate {id} is missing.");
        var kid = certificate.SigningKeyId is { } keyId
            ? await db.SigningKeys.AsNoTracking().Where(k => k.Id == keyId).Select(k => k.Kid).SingleAsync(cancellationToken)
            : null;

        return new IssuedRecord(certificate, exam, institution, kid);
    }
}
