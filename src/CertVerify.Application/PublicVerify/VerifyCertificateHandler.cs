using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;
using CertVerify.Application.Signing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Verification;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CertVerify.Application.PublicVerify;

/// <summary>
/// US-15 and US-16: public verification. The order is fixed (docs/05_API_Design.md 4.4):
/// not found → Invalid; rebuilt payload ≠ stored hash, unknown or untrusted key, bad signature, or not what the ledger says → Tampered;
/// revoked → Revoked; otherwise Authentic. Every attempt is logged with a keyed hash of the IP.
/// </summary>
public sealed partial class VerifyCertificateHandler(
    IIssuedRecordReader records,
    IPublicKeys publicKeys,
    IVerificationLog log,
    IOptions<PublicVerifyOptions> options,
    TimeProvider clock,
    ILogger<VerifyCertificateHandler> logger)
{
    public const int TokenLength = 12;

    public Task<VerificationAnswer> ByTokenAsync(string? token, string? clientIp, CancellationToken cancellationToken = default) =>
        VerifyAsync(
            IsWellFormedToken(token) ? ct => records.FindByTokenAsync(token!, ct) : null,
            VerificationChannel.QrLink, VerificationMethod.Qr, clientIp, cancellationToken);

    /// <summary>
    /// US-16: by certificate number and registration number (case and spaces around them do not matter).
    /// A wrong registration number gives the same Invalid as a number that does not exist.
    /// </summary>
    public Task<VerificationAnswer> ByNumberAsync(NumberSearch search, string? clientIp, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);
        var number = search.CertificateNo?.Trim().ToUpperInvariant() ?? "";
        var registrationNo = search.RegistrationNo?.Trim() ?? "";
        return VerifyAsync(
            CertificateNumberFormat().IsMatch(number) && DigitsFormat().IsMatch(registrationNo)
                ? async ct => WithRegistrationNo(await records.FindByNumberAsync(number, ct), registrationNo)
                : null,
            VerificationChannel.Web, VerificationMethod.CertificateNo, clientIp, cancellationToken);
    }

    /// <summary>
    /// US-16: by exam, year, roll and registration number. Any wrong part gives the same Invalid,
    /// so the answer never tells which field was wrong.
    /// </summary>
    public Task<VerificationAnswer> BySearchAsync(ExamSearch search, string? clientIp, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);
        var wellFormed = Enum.TryParse<ExamType>(search.ExamType?.Trim(), ignoreCase: true, out var examType)
            && Enum.IsDefined(examType)
            && !int.TryParse(search.ExamType, out _)
            && search.Year is >= MinYear and <= MaxYear
            && DigitsFormat().IsMatch(search.RollNo?.Trim() ?? "")
            && DigitsFormat().IsMatch(search.RegistrationNo?.Trim() ?? "");

        return VerifyAsync(
            wellFormed ? async ct => WithRegistrationNo(await records.FindByRollAsync(examType, (short)search.Year!.Value, search.RollNo!.Trim(), ct), search.RegistrationNo!.Trim()) : null,
            VerificationChannel.Web, VerificationMethod.RollSearch, clientIp, cancellationToken);
    }

    /// <summary>
    /// US-17 and US-19 (online): by the signed payload read from the QR, as the website's QR upload and the
    /// mobile app send it. The JWS itself is checked first, so any change inside the QR is Tampered; then the
    /// stored record must still be what was signed and must equal the QR's payload.
    /// </summary>
    public async Task<VerificationAnswer> ByQrAsync(string? qrText, VerificationChannel channel, string? clientIp, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var jws = JwsFromQrText(qrText);
        var kid = CertificateJws.PeekKid(jws);
        IssuedRecord? record = null;
        VerificationAnswer answer;

        using (var key = kid is null ? null : await publicKeys.FindTrustedAsync(kid, cancellationToken))
        {
            var check = CertificateJws.Verify(jws, k => k == kid ? key : null);
            if (check.Result == SignatureCheck.Unreadable)
            {
                answer = new VerificationAnswer(VerificationResult.Invalid, now);
            }
            else if (check.Result != SignatureCheck.Valid)
            {
                // Nothing from the payload is logged: it is not proven, so anyone could have written it.
                logger.LogWarning("A QR payload failed its signature check.");
                answer = new VerificationAnswer(VerificationResult.Tampered, now);
            }
            else
            {
                record = await records.FindByNumberAsync(check.Payload!.CertificateNo, cancellationToken);
                answer = await CheckAsync(record, cancellationToken);
                if (answer.Result is VerificationResult.Authentic or VerificationResult.Revoked
                    && (record!.Kid != check.Kid || !SignedRecord.Canonical(record).AsSpan().SequenceEqual(check.Payload.ToCanonicalJson())))
                {
                    logger.LogWarning("Certificate {CertificateId}: the stored record differs from the signed QR.", record.Certificate.Id);
                    answer = new VerificationAnswer(VerificationResult.Tampered, now);
                }
            }
        }

        await WriteLogAsync(record, answer, channel, VerificationMethod.Qr, clientIp, cancellationToken);
        return answer;
    }

    /// <summary>Longest QR text accepted; a real one is about 470 characters.</summary>
    public const int MaxQrTextLength = 2048;

    /// <summary>The JWS from what the QR holds: the whole link (…/v/{token}#{JWS}) or the JWS alone.</summary>
    private static string? JwsFromQrText(string? qrText)
    {
        if (string.IsNullOrWhiteSpace(qrText) || qrText.Length > MaxQrTextLength)
        {
            return null;
        }

        var text = qrText.Trim();
        var hash = text.LastIndexOf('#');
        return hash >= 0 ? text[(hash + 1)..] : text;
    }

    private const int MinYear = 1990;
    private const int MaxYear = 2100;

    [GeneratedRegex(@"^DEB-[0-9]{4}-[0-9]{7}$")]
    private static partial Regex CertificateNumberFormat();

    [GeneratedRegex(@"^[0-9]{1,20}$")]
    private static partial Regex DigitsFormat();

    /// <summary>The record when it has this registration number, otherwise null.</summary>
    private static IssuedRecord? WithRegistrationNo(IssuedRecord? record, string registrationNo) =>
        record is not null && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(record.Certificate.RegistrationNo), Encoding.UTF8.GetBytes(registrationNo))
            ? record
            : null;

    private async Task<VerificationAnswer> VerifyAsync(
        Func<CancellationToken, Task<IssuedRecord?>>? find, VerificationChannel channel, VerificationMethod method, string? clientIp, CancellationToken cancellationToken)
    {
        var record = find is null ? null : await find(cancellationToken);
        var answer = await CheckAsync(record, cancellationToken);
        await WriteLogAsync(record, answer, channel, method, clientIp, cancellationToken);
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
        if (payload is null || !SignedRecord.MatchesStoredHash(record, canonical) || !record.AgreesWithLedger())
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
            ? new VerificationAnswer(VerificationResult.Revoked, now, shown, RevokedAt: BoardCalendar.Today(record.Revocation!.RevokedAt), KeyId: record.Kid)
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
