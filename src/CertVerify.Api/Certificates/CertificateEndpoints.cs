using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Api.Setup;
using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.Certificates;

/// <summary>Certificate endpoints (docs/05_API_Design.md section 2.4).</summary>
internal static class CertificateEndpoints
{
    /// <summary>Which certificates to list. Every part can be left out; all given parts must match.</summary>
    /// <param name="Status">Only certificates with this status: `Draft`, `PendingApproval`, `Issued` or `Revoked`.</param>
    /// <param name="Search">Part of the certificate number or the student's name, or the start of the roll or registration number.</param>
    /// <param name="ExamId">Only this exam: an `id` from `GET /api/v1/exams`.</param>
    /// <param name="Year">Only exams of this year, for example 2026.</param>
    /// <param name="InstitutionId">Only this institute: an `id` from `GET /api/v1/institutions`.</param>
    /// <param name="BulkUploadId">Only certificates made from this file: an `id` from `GET /api/v1/bulk-uploads`.</param>
    /// <param name="Page">The page, from 1.</param>
    /// <param name="PageSize">How many certificates on a page: 20 when left out, 100 at most.</param>
    public sealed record ListQuery(string? Status, string? Search, Guid? ExamId, int? Year, Guid? InstitutionId, Guid? BulkUploadId, int? Page, int? PageSize);

    /// <summary>The certificate and its status after the step.</summary>
    /// <param name="Id">The id of the certificate.</param>
    /// <param name="Status">Its status now.</param>
    public sealed record StatusResponse(Guid Id, CertificateStatus Status);

    /// <summary>What a certificate gets when it is issued.</summary>
    /// <param name="Id">The id of the certificate.</param>
    /// <param name="Status">Its status now: `Issued`.</param>
    /// <param name="CertificateNo">Its number: `DEB`, the year it was issued, and a running number.</param>
    /// <param name="IssuedAt">When it was issued.</param>
    /// <param name="KeyId">The key that signed it.</param>
    /// <param name="LedgerSequence">The number of its entry in the ledger.</param>
    public sealed record ApprovedResponse(Guid Id, CertificateStatus Status, string CertificateNo, DateTimeOffset IssuedAt, string KeyId, long LedgerSequence);

    /// <summary>Why a certificate is sent back.</summary>
    /// <param name="Reason">What must be corrected, in 5 to 500 characters. The Issuer reads it.</param>
    public sealed record RejectRequest(string? Reason);

    /// <summary>Why a certificate is cancelled.</summary>
    /// <param name="Reason">The reason, in 5 to 500 characters. It is kept for good inside the Board; the public never sees it.</param>
    /// <param name="ConfirmCertificateNo">The number of this certificate, typed again, so that nobody cancels the wrong one.</param>
    public sealed record RevokeRequest(string? Reason, string? ConfirmCertificateNo);

    /// <summary>A cancelled certificate.</summary>
    /// <param name="Id">The id of the certificate.</param>
    /// <param name="Status">Its status now: `Revoked`.</param>
    /// <param name="CertificateNo">Its number.</param>
    /// <param name="RevokedAt">When it was cancelled.</param>
    /// <param name="LedgerSequence">The number of the new entry in the ledger.</param>
    public sealed record RevokedResponse(Guid Id, CertificateStatus Status, string CertificateNo, DateTimeOffset RevokedAt, long LedgerSequence);

    /// <summary>One thing that was done to a certificate.</summary>
    /// <param name="OccurredAt">When it was done.</param>
    /// <param name="UserName">The name of the person who did it.</param>
    /// <param name="Action">What was done: `Create`, `Update`, `Submit`, `Approve`, `Reject`, `Revoke` or `Download`.</param>
    /// <param name="Details">More about it. Each action has its own fields, for example the reason, or the number and the ledger entry.</param>
    public sealed record HistoryResponse(DateTimeOffset OccurredAt, string? UserName, string Action, JsonElement? Details);

    private static readonly ProblemType NoCertificate = ProblemType.NotFound.When("No certificate has this id.", DraftResult.NotFound.Message);
    private static readonly ProblemType NoDraft = ProblemType.InvalidStatus.When("It is not a draft any more, so it cannot be changed.");
    private static readonly ProblemType NotWaiting = ProblemType.InvalidStatus.When(
        "It is not waiting for approval, or somebody else decided a moment ago.", "Certificate is Issued, not PendingApproval.");
    private static readonly ProblemType NoFileYet = ProblemType.InvalidStatus.When(
        "It is not issued. Only an issued certificate has a QR and a PDF.", "Certificate is Draft. Only issued certificates have a QR and PDF.");

    /// <summary>These endpoints take no If-Match, so this comes only when two people act at the same moment.</summary>
    private static readonly ProblemType ChangedMeanwhile = ProblemType.VersionMismatch.When(
        "Somebody changed the draft at the same moment, so nothing was done. Load it again.");

    public static IEndpointRouteBuilder MapCertificateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/certificates").WithTags("Certificates").RequireAuthorization();

        group.MapGet("", ListAsync).WithName("ListCertificates").Answers(Examples.Certificates)
            .MayAnswer(ProblemType.InvalidField("status", "Status must be Draft, PendingApproval, Issued or Revoked.", "The status is not one of the four, or the search text is longer than 150 characters."));
        group.MapPost("", CreateDraftAsync).WithName("CreateDraft").RequireAuthorization(StaffRoles.Issuer)
            .Takes(Examples.Draft).Answers(Examples.IsDraft, StatusCodes.Status201Created).Sends(Location($"/api/v1/certificates/{Examples.IsDraft.Id}"), ETagHeader)
            .MayAnswer(ProblemType.DuplicateRoll, ProblemType.InvalidField("gpa", "GPA must be between 0.00 and 5.00."));
        group.MapGet("/{id:guid}", GetAsync).WithName("GetCertificate").Answers(Examples.Certificate).Sends(ETagHeader).MayAnswer(NoCertificate);
        group.MapPut("/{id:guid}", UpdateDraftAsync).WithName("UpdateDraft").RequireAuthorization(StaffRoles.Issuer)
            .Takes(Examples.Draft).Answers(Examples.IsDraft).Sends(ETagHeader)
            .MayAnswer(
                ProblemType.NotCreator, NoCertificate, NoDraft, ProblemType.DuplicateRoll, ProblemType.VersionMismatch,
                ProblemType.InvalidField("gpa", "GPA must be between 0.00 and 5.00."), ProblemType.IfMatchRequired);
        group.MapDelete("/{id:guid}", DeleteDraftAsync).WithName("DeleteDraft").RequireAuthorization(StaffRoles.Issuer)
            .AnswersNothing()
            .MayAnswer(ProblemType.NotCreator, NoCertificate, NoDraft, ChangedMeanwhile);
        group.MapPost("/{id:guid}/submit", SubmitDraftAsync).WithName("SubmitDraft").RequireAuthorization(StaffRoles.Issuer)
            .Answers(Examples.IsWaiting)
            .MayAnswer(ProblemType.NotCreator, NoCertificate, NoDraft, ChangedMeanwhile);
        group.MapPost("/{id:guid}/approve", ApproveAsync).WithName("ApproveCertificate").RequireAuthorization(StaffRoles.Approver)
            .Answers(Examples.IsIssued)
            .MayAnswer(ProblemType.MakerChecker, NoCertificate, NotWaiting, ProblemType.SigningUnavailable, ProblemType.LedgerBusy);
        group.MapPost("/{id:guid}/reject", RejectAsync).WithName("RejectCertificate").RequireAuthorization(StaffRoles.Approver)
            .Takes(Examples.Rejection).Answers(Examples.IsDraft)
            .MayAnswer(
                ProblemType.MakerChecker, NoCertificate, NotWaiting,
                ProblemType.InvalidField("reason", "Write a reason of 5 to 500 characters, so the Issuer knows what to fix.", "The reason is missing, too short or too long."));
        group.MapPost("/{id:guid}/revoke", RevokeAsync).WithName("RevokeCertificate").RequireAuthorization(StaffRoles.Approver)
            .Takes(Examples.Revocation).Answers(Examples.IsRevoked)
            .MayAnswer(
                NoCertificate,
                ProblemType.InvalidStatus.When("It is not issued, or somebody else revoked it a moment ago.", "Certificate is Revoked, not Issued."),
                ProblemType.InvalidField(
                    "confirmCertificateNo", "Type the number of this certificate to confirm.", "The number is not the one of this certificate, or the reason is missing, too short or too long."),
                ProblemType.LedgerBusy);
        group.MapGet("/{id:guid}/history", HistoryAsync).WithName("GetCertificateHistory").Answers(Examples.History).MayAnswer(NoCertificate);
        group.MapGet("/{id:guid}/qr.png", QrPngAsync).WithName("GetCertificateQr").RequireAuthorization(ApiAuthentication.IssuerOrApprover)
            .AnswersFile("image/png").Sends(FileName("DEB-2026-0000001-qr.png"))
            .MayAnswer(NoCertificate, NoFileYet, ProblemType.RecordMismatch, ProblemType.InvalidField("size", "Size must be from 300 to 2000 pixels.", "The size is too small or too large."));
        group.MapGet("/{id:guid}/certificate.pdf", PdfAsync).WithName("GetCertificatePdf").RequireAuthorization(ApiAuthentication.IssuerOrApprover)
            .AnswersFile("application/pdf").Sends(FileName("DEB-2026-0000001.pdf"))
            .MayAnswer(NoCertificate, NoFileYet, ProblemType.RecordMismatch);

        return app;
    }

    /// <summary>Search the certificates</summary>
    /// <remarks>
    /// The newest comes first. With `status` = `PendingApproval` the oldest comes first, so that nothing waits forever.
    /// </remarks>
    /// <returns>One page of certificates.</returns>
    internal static async Task<IResult> ListAsync(
        [AsParameters] ListQuery query, IValidator<CertificateFilter> validator, ICertificateReader reader, CancellationToken ct)
    {
        CertificateStatus? status = null;
        if (!string.IsNullOrEmpty(query.Status))
        {
            if (!Enum.GetNames<CertificateStatus>().Contains(query.Status, StringComparer.OrdinalIgnoreCase))
            {
                return ApiProblems.Validation(new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be Draft, PendingApproval, Issued or Revoked."],
                });
            }
            status = Enum.Parse<CertificateStatus>(query.Status, ignoreCase: true);
        }

        var filter = new CertificateFilter(status, query.Search, query.ExamId, query.Year, query.InstitutionId, query.BulkUploadId);
        if (validator.Validate(filter) is { IsValid: false } invalid)
        {
            return ApiProblems.Validation(invalid);
        }

        var (page, size) = PagedResult<CertificateSummary>.Clamp(query.Page, query.PageSize);
        return TypedResults.Ok(await reader.ListAsync(filter, page, size, ct));
    }

    /// <summary>One certificate with all its fields</summary>
    /// <remarks>
    /// Also the private ones, which the public never sees: the registration number, the date of birth and the names of the parents.
    ///
    /// The answer has an `ETag` header. You need it to change the draft.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>The certificate.</returns>
    internal static async Task<IResult> GetAsync(Guid id, ICertificateReader reader, HttpContext http, CancellationToken ct)
    {
        var certificate = await reader.GetAsync(id, ct);
        if (certificate is null)
        {
            return ApiProblems.NotFound(DraftResult.NotFound.Message!);
        }

        http.Response.Headers.ETag = ETag(certificate.Version);
        return TypedResults.Ok(certificate);
    }

    /// <summary>Who did what to this certificate, and when</summary>
    /// <remarks>
    /// The oldest comes first. The entries are those of the audit log, so nobody can change them.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>Every step since the draft was made.</returns>
    internal static async Task<IResult> HistoryAsync(Guid id, IAuditLogReader reader, IMapper mapper, CancellationToken ct) =>
        await reader.CertificateHistoryAsync(id, ct) is { } items
            ? TypedResults.Ok(mapper.Map<IReadOnlyList<HistoryResponse>>(items))
            : ApiProblems.NotFound(DraftResult.NotFound.Message!);

    /// <summary>Issuer: a new draft</summary>
    /// <remarks>
    /// `examId` is an `id` from `GET /api/v1/exams`, and `institutionId` is one from `GET /api/v1/institutions`. A roll number can be used only once in an exam.
    ///
    /// A draft has no number yet, and the public cannot find it.
    /// </remarks>
    /// <param name="fields">All fields of the certificate.</param>
    /// <returns>The draft is saved.</returns>
    internal static async Task<IResult> CreateDraftAsync(DraftFields fields, CreateDraftHandler handler, HttpContext http, CancellationToken ct)
    {
        var result = await handler.HandleAsync(fields, ct);
        if (result.Status != DraftStatus.Done)
        {
            return Failure(result);
        }

        http.Response.Headers.ETag = ETag(result.Version!.Value);
        return TypedResults.Created($"/api/v1/certificates/{result.Id}", new StatusResponse(result.Id!.Value, CertificateStatus.Draft));
    }

    /// <summary>Issuer: change your own draft</summary>
    /// <remarks>
    /// First read the draft with `GET /api/v1/certificates/{id}` and keep its `ETag` header. Then send all fields, also those that stay the same, with that ETag in `If-Match`. If somebody saved the draft in between, the answer is 412 and nothing is changed.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <param name="fields">All fields of the certificate.</param>
    /// <returns>The draft is saved. Use the `ETag` header of this answer for your next change.</returns>
    // [Required] is for the description only. Nothing checks it, so a missing header gets the answer below.
    internal static async Task<IResult> UpdateDraftAsync(
        Guid id,
        DraftFields fields,
        [Required, FromHeader(Name = "If-Match"), Description("The `ETag` header from reading the draft, with its quotation marks, for example `\"2031\"`.")] string? ifMatch,
        UpdateDraftHandler handler,
        HttpContext http,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return ApiProblems.IfMatchRequired();
        }
        if (!TryReadETag(ifMatch, out var version))
        {
            return ApiProblems.VersionMismatch(DraftResult.VersionMismatch.Message!);
        }

        var result = await handler.HandleAsync(id, version, fields, ct);
        if (result.Status != DraftStatus.Done)
        {
            return Failure(result);
        }

        http.Response.Headers.ETag = ETag(result.Version!.Value);
        return TypedResults.Ok(new StatusResponse(id, CertificateStatus.Draft));
    }

    /// <summary>Issuer: delete your own draft</summary>
    /// <remarks>
    /// Only a draft can be deleted, and the audit log keeps a note of it. An issued certificate stays for good; an Approver can only revoke it.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>The draft is deleted.</returns>
    internal static async Task<IResult> DeleteDraftAsync(Guid id, DeleteDraftHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == DraftStatus.Done ? TypedResults.NoContent() : Failure(result);
    }

    /// <summary>Issuer: send your draft for approval</summary>
    /// <remarks>
    /// From now on it cannot be changed. It comes back as a draft when an Approver rejects it.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>The certificate waits for an Approver.</returns>
    internal static async Task<IResult> SubmitDraftAsync(Guid id, SubmitDraftHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == DraftStatus.Done
            ? TypedResults.Ok(new StatusResponse(id, CertificateStatus.PendingApproval))
            : Failure(result);
    }

    /// <summary>Approver: sign and issue the certificate</summary>
    /// <remarks>
    /// The certificate gets its number, the Board's signature and an entry in the ledger, all of them or none. From now on everyone can check it.
    ///
    /// Nobody can approve a certificate they created, not even a Super Admin.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>The certificate is issued.</returns>
    internal static async Task<IResult> ApproveAsync(Guid id, ApproveCertificateHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == ReviewStatus.Done
            ? TypedResults.Ok(mapper.Map<ApprovedResponse>(result.Issued))
            : Failure(result);
    }

    /// <summary>Approver: send it back with a reason</summary>
    /// <remarks>
    /// It is a draft again. The Issuer reads the reason in `rejectionReason`, corrects the draft and sends it again.
    ///
    /// Nobody can reject a certificate they created.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <param name="body">The reason.</param>
    /// <returns>The certificate is a draft again.</returns>
    internal static async Task<IResult> RejectAsync(Guid id, RejectRequest? body, RejectCertificateHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, body?.Reason, ct);
        return result.Status == ReviewStatus.Done
            ? TypedResults.Ok(new StatusResponse(id, CertificateStatus.Draft))
            : Failure(result);
    }

    /// <summary>Approver: cancel an issued certificate, for good</summary>
    /// <remarks>
    /// Everyone who checks the certificate sees `Revoked` from now on, but not the reason. This cannot be undone.
    ///
    /// Unlike the approval, you may do this with a certificate you created.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <param name="body">The reason, and the number to confirm.</param>
    /// <returns>The certificate is cancelled, and the ledger has an entry about it.</returns>
    internal static async Task<IResult> RevokeAsync(Guid id, RevokeRequest? body, RevokeCertificateHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, body?.Reason, body?.ConfirmCertificateNo, ct);
        return result.Status == ReviewStatus.Done
            ? TypedResults.Ok(mapper.Map<RevokedResponse>(result.Revoked))
            : Failure(result);
    }

    private const int MinQrSize = 300;
    private const int MaxQrSize = 2000;
    private const int DefaultQrSize = 600;
    private const int PdfQrSize = 600;

    /// <summary>Download the QR of an issued certificate</summary>
    /// <remarks>
    /// The QR holds the link to the public check and, after the `#`, the signed certificate itself. So it can be checked without the internet too.
    ///
    /// Each download is written to the audit log.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <param name="size" example="600">How many pixels wide it is at least, from 300 to 2000. Without it, 600.</param>
    /// <returns>The image.</returns>
    internal static async Task<IResult> QrPngAsync(Guid id, int? size, GetCertificateDocumentHandler handler, IQrCodeImages qr, HttpContext http, CancellationToken ct)
    {
        var pixels = size ?? DefaultQrSize;
        if (pixels is < MinQrSize or > MaxQrSize)
        {
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["size"] = [$"Size must be from {MinQrSize} to {MaxQrSize} pixels."],
            });
        }

        var result = await handler.HandleAsync(id, DocumentFile.Qr, ct);
        if (result.Status != DocumentStatus.Done)
        {
            return Failure(result);
        }

        NoStore(http);
        return TypedResults.File(qr.Png(result.Document!.QrContent, pixels), "image/png", $"{result.Document.CertificateNo}-qr.png");
    }

    /// <summary>Download an issued certificate as a PDF</summary>
    /// <remarks>
    /// One page with all fields and the QR, ready to print. It shows private data, so give it only to the student.
    ///
    /// Each download is written to the audit log.
    /// </remarks>
    /// <param name="id">The `id` of the certificate, from the list.</param>
    /// <returns>The PDF.</returns>
    internal static async Task<IResult> PdfAsync(Guid id, GetCertificateDocumentHandler handler, IQrCodeImages qr, ICertificatePdf pdf, HttpContext http, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, DocumentFile.Pdf, ct);
        if (result.Status != DocumentStatus.Done)
        {
            return Failure(result);
        }

        var document = result.Document!;
        NoStore(http);
        return TypedResults.File(pdf.Render(document, qr.Png(document.QrContent, PdfQrSize)), "application/pdf", $"{document.CertificateNo}.pdf");
    }

    // The PDF holds private data (parents' names, date of birth): no shared or browser caches.
    private static void NoStore(HttpContext http) => http.Response.Headers.CacheControl = "no-store";

    private static IResult Failure(DocumentResult result) => result.Status switch
    {
        DocumentStatus.NotFound => ApiProblems.NotFound(result.Message!),
        DocumentStatus.NotIssued => ApiProblems.InvalidStatus(result.Message!),
        DocumentStatus.RecordMismatch => ApiProblems.RecordMismatch(result.Message!),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };

    private static IResult Failure(ReviewResult result) => result.Status switch
    {
        ReviewStatus.Invalid => ApiProblems.Validation(result.Errors!),
        ReviewStatus.NotFound => ApiProblems.NotFound(result.Message!),
        ReviewStatus.WrongStatus => ApiProblems.InvalidStatus(result.Message!),
        ReviewStatus.OwnDraft => ApiProblems.MakerChecker(result.Message!),
        ReviewStatus.SigningUnavailable => ApiProblems.SigningUnavailable(result.Message!),
        ReviewStatus.LedgerBusy => ApiProblems.LedgerBusy(result.Message!),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };

    private static IResult Failure(DraftResult result) => result.Status switch
    {
        DraftStatus.Invalid => ApiProblems.Validation(result.Errors!),
        DraftStatus.DuplicateRoll => ApiProblems.DuplicateRoll(result.Message!),
        DraftStatus.NotFound => ApiProblems.NotFound(result.Message!),
        DraftStatus.NotCreator => ApiProblems.NotCreator(result.Message!),
        DraftStatus.WrongStatus => ApiProblems.InvalidStatus(result.Message!),
        DraftStatus.VersionMismatch => ApiProblems.VersionMismatch(result.Message!),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };

    private static string ETag(ulong version) => $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    private static bool TryReadETag(string header, out ulong version)
    {
        var value = header.Trim();
        if (value.StartsWith("W/", StringComparison.Ordinal))
        {
            value = value[2..];
        }
        return ulong.TryParse(value.Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out version);
    }
}
