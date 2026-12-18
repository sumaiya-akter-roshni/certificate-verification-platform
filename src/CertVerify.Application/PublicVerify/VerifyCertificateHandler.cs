using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;
using CertVerify.Application.Signing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Verification;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CertVerify.Application.PublicVerify;

/// <summary>
/// US-15: public verification. The order is fixed (docs/05_API_Design.md 4.4):
/// not found → Invalid; rebuilt payload ≠ stored hash, unknown or untrusted key, or bad signature → Tampered;
/// revoked → Revoked; otherwise Authentic. Every attempt is logged with a keyed hash of the IP.
/// </summary>
public sealed class VerifyCertificateHandler(
    IIssuedRecordReader records,
    IPublicKeys publicKeys,
    IVerificationLog log,
    IOptions<PublicVerifyOptions> options,
    TimeProvider clock,
    ILogger<VerifyCertificateHandler> logger)
{
    public const int TokenLength = 12;

    public async Task<VerificationAnswer> ByTokenAsync(string? token, string? clientIp, CancellationToken cancellationToken = default)
    {
        var record = IsWellFormedToken(token) ? await records.FindByTokenAsync(token!, cancellationToken) : null;
        var answer = await CheckAsync(record, cancellationToken);
        await WriteLogAsync(record, answer, VerificationChannel.QrLink, VerificationMethod.Qr, clientIp, cancellationToken);
        return answer;
    }

    private static bool IsWellFormedToken(string? token) =>
        token is { Length: TokenLength } && Base64Url.IsValid(token);

    private async Task<VerificationAnswer> CheckAsync(IssuedRecord? record, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var c = record?.Certificate;
        if (record is null || c!.Status is not (CertificateStatus.Issued or CertificateStatus.Revoked) || c.Signature is null || record.Kid is null)
        {
            return new VerificationAnswer(VerificationResult.Invalid, now);
        }

        var canonical = SignedRecord.Canonical(record);
        var payload = await VerifySignatureAsync(record, canonical, cancellationToken);
        if (payload is null || !SignedRecord.MatchesStoredHash(record, canonical))
        {
            logger.LogWarning("Certificate {CertificateId} failed verification as Tampered.", c.Id);
            return new VerificationAnswer(VerificationResult.Tampered, now);
        }

        var shown = new PublicCertificate(
            payload.CertificateNo,
            payload.StudentName,
            payload.Exam,
            payload.Year,
            payload.Group,
            record.Institution.Name,
            payload.InstitutionEiin,
            decimal.Parse(payload.Gpa, CultureInfo.InvariantCulture),
            DateOnly.ParseExact(payload.IssueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        return c.Status == CertificateStatus.Revoked
            ? new VerificationAnswer(VerificationResult.Revoked, now, shown, RevokedAt: record.RevokedAt is { } at ? BoardCalendar.Today(at) : null, KeyId: record.Kid)
            : new VerificationAnswer(VerificationResult.Authentic, now, shown, KeyId: record.Kid);
    }

    /// <summary>The signed payload when the stored signature checks with a trusted public key over the rebuilt bytes; otherwise null.</summary>
    private async Task<CertificatePayload?> VerifySignatureAsync(IssuedRecord record, byte[] canonical, CancellationToken cancellationToken)
    {
        using var key = await publicKeys.FindTrustedAsync(record.Kid!, cancellationToken);
        if (key is null)
        {
            return null;
        }

        var jws = CertificateJws.Compact(CertificateJws.SigningInput(record.Kid!, canonical), record.Certificate.Signature!);
        var check = CertificateJws.Verify(jws, kid => kid == record.Kid ? key : null);
        return check.Result == SignatureCheck.Valid ? check.Payload : null;
    }

    private async Task WriteLogAsync(
        IssuedRecord? record, VerificationAnswer answer, VerificationChannel channel, VerificationMethod method, string? clientIp, CancellationToken cancellationToken)
    {
        try
        {
            await log.WriteAsync(new VerificationLog
            {
                CertificateId = record?.Certificate.Id,
                Channel = channel,
                Method = method,
                Result = answer.Result,
                IpHash = HashIp(clientIp),
                VerifiedAt = answer.CheckedAt,
            }, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The verifier still gets the answer; a missing log line must not hide a genuine certificate.
            logger.LogError(e, "Could not write the verification log ({Result}).", answer.Result);
        }
    }

    private byte[]? HashIp(string? clientIp)
    {
        var key = options.Value.IpHashKey;
        return string.IsNullOrEmpty(key) || string.IsNullOrEmpty(clientIp)
            ? null
            : HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(clientIp));
    }
}
