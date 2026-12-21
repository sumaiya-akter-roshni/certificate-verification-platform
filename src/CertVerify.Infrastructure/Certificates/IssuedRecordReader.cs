using System.Linq.Expressions;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class IssuedRecordReader(CertVerifyDbContext db, IMasterDataReader masterData) : IIssuedRecordReader
{
    public Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReadAsync(c => c.Id == id, cancellationToken);

    public Task<IssuedRecord?> FindByTokenAsync(string token, CancellationToken cancellationToken = default) =>
        ReadAsync(c => c.VerificationToken == token, cancellationToken);

    public Task<IssuedRecord?> FindByNumberAsync(string certificateNo, CancellationToken cancellationToken = default) =>
        ReadAsync(c => c.CertificateNo == certificateNo, cancellationToken);

    public Task<IssuedRecord?> FindByRollAsync(ExamType examType, short year, string rollNo, CancellationToken cancellationToken = default) =>
        ReadAsync(c => c.RollNo == rollNo && db.Exams.Any(e => e.Id == c.ExamId && e.Type == examType && e.Year == year), cancellationToken);

    private async Task<IssuedRecord?> ReadAsync(Expression<Func<Certificate, bool>> match, CancellationToken cancellationToken)
    {
        while (await db.Certificates.AsNoTracking().SingleOrDefaultAsync(match, cancellationToken) is { } certificate)
        {
            var record = await CompleteAsync(certificate, cancellationToken);

            // An approval or revocation saved between these queries would look like a certificate that differs from the
            // ledger, so read again. An issued certificate changes at most once more, so this ends.
            if (await db.Certificates.AnyAsync(c => c.Id == certificate.Id && c.RowVersion == certificate.RowVersion, cancellationToken))
            {
                return record;
            }
        }

        return null;
    }

    private async Task<IssuedRecord> CompleteAsync(Certificate certificate, CancellationToken cancellationToken)
    {
        var exam = await masterData.FindExamAsync(certificate.ExamId, cancellationToken)
            ?? throw new InvalidOperationException($"Exam {certificate.ExamId} of certificate {certificate.Id} is missing.");
        var institution = await masterData.FindInstitutionAsync(certificate.InstitutionId, cancellationToken)
            ?? throw new InvalidOperationException($"Institution {certificate.InstitutionId} of certificate {certificate.Id} is missing.");
        var kid = certificate.SigningKeyId is { } keyId
            ? await db.SigningKeys.AsNoTracking().Where(k => k.Id == keyId).Select(k => k.Kid).SingleAsync(cancellationToken)
            : null;
        var revocation = await db.Revocations.AsNoTracking().SingleOrDefaultAsync(r => r.CertificateId == certificate.Id, cancellationToken);
        var entries = await db.LedgerEntries.AsNoTracking().Where(e => e.CertificateId == certificate.Id).ToListAsync(cancellationToken);

        return new IssuedRecord(certificate, exam, institution, kid, revocation, entries);
    }
}
