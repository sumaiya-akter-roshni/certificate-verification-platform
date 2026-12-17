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
}

/// <summary>What an issued certificate got on approval (docs/05_API_Design.md 2.4).</summary>
public sealed record IssuedCertificate(Guid Id, string CertificateNo, DateTimeOffset IssuedAt, string Kid, long LedgerSequence);

/// <summary>The answer of approve and reject.</summary>
public sealed record ReviewResult(
    ReviewStatus Status,
    IssuedCertificate? Issued = null,
    string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static ReviewResult NotFound { get; } = new(ReviewStatus.NotFound, Message: "This certificate does not exist.");

    public static ReviewResult WrongStatus(CertificateStatus status) =>
        new(ReviewStatus.WrongStatus, Message: $"Certificate is {status}, not PendingApproval.");

    public static ReviewResult ChangedMeanwhile { get; } =
        new(ReviewStatus.WrongStatus, Message: "Someone else acted on this certificate first. Reload to see its status.");

    /// <summary>Null when the user may approve or reject; otherwise why not (FR-CERT-07: never your own draft).</summary>
    public static ReviewResult? CannotReview(Certificate? certificate, Guid userId) => certificate switch
    {
        null => NotFound,
        { Status: not CertificateStatus.PendingApproval } => WrongStatus(certificate.Status),
        { CreatedById: var creator } when creator == userId =>
            new(ReviewStatus.OwnDraft, Message: "You cannot approve or reject a certificate you created."),
        _ => null,
    };
}
