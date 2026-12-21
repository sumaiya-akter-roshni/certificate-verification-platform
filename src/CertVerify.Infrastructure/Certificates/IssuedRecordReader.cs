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
        ReadAsync(db.Certificates.Where(c => c.Id == id), cancellationToken);

    public Task<IssuedRecord?> FindByTokenAsync(string token, CancellationToken cancellationToken = default) =>
        ReadAsync(db.Certificates.Where(c => c.VerificationToken == token), cancellationToken);

    public Task<IssuedRecord?> FindByNumberAsync(string certificateNo, CancellationToken cancellationToken = default) =>
        ReadAsync(db.Certificates.Where(c => c.CertificateNo == certificateNo), cancellationToken);

    public Task<IssuedRecord?> FindByRollAsync(ExamType examType, short year, string rollNo, CancellationToken cancellationToken = default) =>
        ReadAsync(
            db.Certificates.Where(c => c.RollNo == rollNo && db.Exams.Any(e => e.Id == c.ExamId && e.Type == examType && e.Year == year)),
            cancellationToken);

    private async Task<IssuedRecord?> ReadAsync(IQueryable<Certificate> query, CancellationToken cancellationToken)
    {
        // One query on purpose: with two, a certificate revoked in between would not agree with its ledger entries.
        var found = await query.AsNoTracking()
            .Select(c => new { Certificate = c, LedgerEntries = db.LedgerEntries.Where(e => e.CertificateId == c.Id).ToList() })
            .AsSingleQuery()
            .SingleOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        var certificate = found.Certificate;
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

        return new IssuedRecord(certificate, exam, institution, kid, revokedAt, found.LedgerEntries);
    }
}
