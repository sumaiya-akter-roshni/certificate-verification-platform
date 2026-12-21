using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

public enum ReviewStatus
{
    Done,
    Invalid,
    NotFound,
    WrongStatus,
    OwnDraft,
    SigningUnavailable,
    LedgerBusy,
}

/// <summary>What an issued certificate got on approval (docs/05_API_Design.md 2.4).</summary>
public sealed record IssuedCertificate(Guid Id, string CertificateNo, DateTimeOffset IssuedAt, string Kid, long LedgerSequence);

/// <summary>What revoking a certificate gives back.</summary>
public sealed record RevokedCertificate(Guid Id, string CertificateNo, DateTimeOffset RevokedAt, long LedgerSequence);

/// <summary>The answer of approve, reject and revoke.</summary>
public sealed record ReviewResult(
    ReviewStatus Status,
    IssuedCertificate? Issued = null,
    string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    RevokedCertificate? Revoked = null)
{
    public static ReviewResult NotFound { get; } = new(ReviewStatus.NotFound, Message: "This certificate does not exist.");

    public static ReviewResult WrongStatus(CertificateStatus status, CertificateStatus expected) =>
        new(ReviewStatus.WrongStatus, Message: $"Certificate is {status}, not {expected}.");

    public static ReviewResult InvalidField(string field, string message) =>
        new(ReviewStatus.Invalid, Errors: new Dictionary<string, string[]> { [field] = [message] });

    public static ReviewResult ChangedMeanwhile { get; } =
        new(ReviewStatus.WrongStatus, Message: "Someone else acted on this certificate first. Reload to see its status.");

    public static ReviewResult LedgerBusy { get; } =
        new(ReviewStatus.LedgerBusy, Message: "Many certificates are being written to the ledger now, so nothing was saved. Try again in a minute.");

    /// <summary>Null when the user may approve or reject; otherwise why not (FR-CERT-07: never your own draft).</summary>
    public static ReviewResult? CannotReview(Certificate? certificate, Guid userId) => certificate switch
    {
        null => NotFound,
        { Status: not CertificateStatus.PendingApproval } => WrongStatus(certificate.Status, CertificateStatus.PendingApproval),
        { CreatedById: var creator } when creator == userId =>
            new(ReviewStatus.OwnDraft, Message: "You cannot approve or reject a certificate you created."),
        _ => null,
    };
}
