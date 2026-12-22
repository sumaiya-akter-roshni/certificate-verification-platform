using System.Globalization;
using System.Text.Json;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using CertVerify.Application.Auditing;
using CertVerify.Application.Certificates;
using CertVerify.Application.Certificates.Documents;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CertVerify.Api.Certificates;

/// <summary>Certificate endpoints (docs/05_API_Design.md section 2.4).</summary>
internal static class CertificateEndpoints
{
    /// <param name="Status">Draft, PendingApproval, Issued or Revoked.</param>
    /// <param name="Search">Part of the number or name, or the start of the roll or registration number.</param>
    public sealed record ListQuery(string? Status, string? Search, Guid? ExamId, int? Year, Guid? InstitutionId, Guid? BulkUploadId, int? Page, int? PageSize);

    public sealed record StatusResponse(Guid Id, CertificateStatus Status);

    public sealed record ApprovedResponse(Guid Id, CertificateStatus Status, string CertificateNo, DateTimeOffset IssuedAt, string KeyId, long LedgerSequence);

    public sealed record RejectRequest(string? Reason);

    /// <param name="Reason">Kept inside the Board; the public never sees it.</param>
    /// <param name="ConfirmCertificateNo">The number of the certificate, typed again.</param>
    public sealed record RevokeRequest(string? Reason, string? ConfirmCertificateNo);

    public sealed record RevokedResponse(Guid Id, CertificateStatus Status, string CertificateNo, DateTimeOffset RevokedAt, long LedgerSequence);

    /// <param name="Details">For example the reason, or the number and ledger entry. Never private values of the student.</param>
    public sealed record HistoryResponse(DateTimeOffset OccurredAt, string? UserName, string Action, JsonElement? Details);

    public static IEndpointRouteBuilder MapCertificateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/certificates").WithTags("Certificates").RequireAuthorization();

        group.MapGet("", ListAsync).WithSummary("Search and filter, newest first. status: Draft, PendingApproval, Issued or Revoked").Produces<PagedResult<CertificateSummary>>().MayAnswer(422);
        group.MapGet("/{id:guid}", GetAsync).WithSummary("One certificate. The ETag header is needed to edit it").Produces<CertificateDetails>().MayAnswer(404);
        group.MapGet("/{id:guid}/history", HistoryAsync).WithSummary("Who did what to this certificate and when, oldest first").Produces<IReadOnlyList<HistoryResponse>>().MayAnswer(404);
        group.MapPost("", CreateDraftAsync).RequireAuthorization(StaffRoles.Issuer).WithSummary("Issuer: create a draft").Produces<StatusResponse>(StatusCodes.Status201Created).MayAnswer(409, 422);
        group.MapPut("/{id:guid}", UpdateDraftAsync).RequireAuthorization(StaffRoles.Issuer).WithSummary("Issuer: edit your own draft. Send the ETag in If-Match").Produces<StatusResponse>().MayAnswer(404, 409, 412, 422, 428);
        group.MapDelete("/{id:guid}", DeleteDraftAsync).RequireAuthorization(StaffRoles.Issuer).WithSummary("Issuer: delete your own draft").Produces(StatusCodes.Status204NoContent).MayAnswer(404, 409);
        group.MapPost("/{id:guid}/submit", SubmitDraftAsync).RequireAuthorization(StaffRoles.Issuer).WithSummary("Issuer: send a draft for approval").Produces<StatusResponse>().MayAnswer(404, 409, 422);
        group.MapPost("/{id:guid}/approve", ApproveAsync).RequireAuthorization(StaffRoles.Approver).WithSummary("Approver: sign and issue. Never your own draft").Produces<ApprovedResponse>().MayAnswer(404, 409, 503);
        group.MapPost("/{id:guid}/reject", RejectAsync).RequireAuthorization(StaffRoles.Approver).WithSummary("Approver: send back with a reason").Produces<StatusResponse>().MayAnswer(404, 409, 422);
        group.MapPost("/{id:guid}/revoke", RevokeAsync).RequireAuthorization(StaffRoles.Approver).WithSummary("Approver: revoke an issued certificate, for good").Produces<RevokedResponse>().MayAnswer(404, 409, 422, 503);
        group.MapGet("/{id:guid}/qr.png", QrPngAsync).RequireAuthorization(ApiAuthentication.IssuerOrApprover).WithSummary("QR image of an issued certificate").Produces(StatusCodes.Status200OK, contentType: "image/png").MayAnswer(404, 409, 422);
        group.MapGet("/{id:guid}/certificate.pdf", PdfAsync).RequireAuthorization(ApiAuthentication.IssuerOrApprover).WithSummary("PDF of an issued certificate").Produces(StatusCodes.Status200OK, contentType: "application/pdf").MayAnswer(404, 409);

        return app;
    }

    private static async Task<IResult> ListAsync(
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

    private static async Task<IResult> GetAsync(Guid id, ICertificateReader reader, HttpContext http, CancellationToken ct)
    {
        var certificate = await reader.GetAsync(id, ct);
        if (certificate is null)
        {
            return ApiProblems.NotFound(DraftResult.NotFound.Message!);
        }

        http.Response.Headers.ETag = ETag(certificate.Version);
        return TypedResults.Ok(certificate);
    }

    private static async Task<IResult> HistoryAsync(Guid id, IAuditLogReader reader, IMapper mapper, CancellationToken ct) =>
        await reader.CertificateHistoryAsync(id, ct) is { } items
            ? TypedResults.Ok(mapper.Map<IReadOnlyList<HistoryResponse>>(items))
            : ApiProblems.NotFound(DraftResult.NotFound.Message!);

    private static async Task<IResult> CreateDraftAsync(DraftFields fields, CreateDraftHandler handler, HttpContext http, CancellationToken ct)
    {
        var result = await handler.HandleAsync(fields, ct);
        if (result.Status != DraftStatus.Done)
        {
            return Failure(result);
        }

        http.Response.Headers.ETag = ETag(result.Version!.Value);
        return TypedResults.Created($"/api/v1/certificates/{result.Id}", new StatusResponse(result.Id!.Value, CertificateStatus.Draft));
    }

    private static async Task<IResult> UpdateDraftAsync(
        Guid id,
        DraftFields fields,
        [FromHeader(Name = "If-Match")] string? ifMatch,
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

    private static async Task<IResult> DeleteDraftAsync(Guid id, DeleteDraftHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == DraftStatus.Done ? TypedResults.NoContent() : Failure(result);
    }

    private static async Task<IResult> SubmitDraftAsync(Guid id, SubmitDraftHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == DraftStatus.Done
            ? TypedResults.Ok(new StatusResponse(id, CertificateStatus.PendingApproval))
            : Failure(result);
    }

    private static async Task<IResult> ApproveAsync(Guid id, ApproveCertificateHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == ReviewStatus.Done
            ? TypedResults.Ok(mapper.Map<ApprovedResponse>(result.Issued))
            : Failure(result);
    }

    private static async Task<IResult> RejectAsync(Guid id, RejectRequest? body, RejectCertificateHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, body?.Reason, ct);
        return result.Status == ReviewStatus.Done
            ? TypedResults.Ok(new StatusResponse(id, CertificateStatus.Draft))
            : Failure(result);
    }

    private static async Task<IResult> RevokeAsync(Guid id, RevokeRequest? body, RevokeCertificateHandler handler, IMapper mapper, CancellationToken ct)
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

    private static async Task<IResult> QrPngAsync(Guid id, int? size, GetCertificateDocumentHandler handler, IQrCodeImages qr, HttpContext http, CancellationToken ct)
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

    private static async Task<IResult> PdfAsync(Guid id, GetCertificateDocumentHandler handler, IQrCodeImages qr, ICertificatePdf pdf, HttpContext http, CancellationToken ct)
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
