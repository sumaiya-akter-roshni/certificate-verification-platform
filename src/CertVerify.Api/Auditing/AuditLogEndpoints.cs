using System.Globalization;
using System.Text;
using System.Text.Json;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Users;
using FluentValidation;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.Auditing;

/// <summary>US-24: read, filter and export the audit log (docs/05_API_Design.md section 2.6). There is no way to change it.</summary>
internal static class AuditLogEndpoints
{
    /// <summary>One thing that somebody did.</summary>
    /// <param name="Id">The number of the entry. A newer entry has a higher one.</param>
    /// <param name="OccurredAt">When it was done.</param>
    /// <param name="UserId">The account that did it. Null when nobody was signed in, for example at a login with an unknown email address.</param>
    /// <param name="UserName">The name of that person.</param>
    /// <param name="UserEmail">The email address of that person.</param>
    /// <param name="Action">What was done, for example `Approve`.</param>
    /// <param name="EntityType">What it was done to: `Certificate`, `BulkUpload`, `Exam`, `Institution`, `User`, `Ledger`, `SigningKey` or `AuditLog`.</param>
    /// <param name="EntityId">The id of that thing. Null when there is no single one.</param>
    /// <param name="CertificateNo">The certificate number, when the entry is about an issued certificate.</param>
    /// <param name="Details">More about it. Each action has its own fields, for example the reason, or the old and the new value.</param>
    /// <param name="IpAddress">The address the request came from.</param>
    public sealed record AuditLogResponse(
        long Id,
        DateTimeOffset OccurredAt,
        Guid? UserId,
        string? UserName,
        string? UserEmail,
        string Action,
        string EntityType,
        string? EntityId,
        string? CertificateNo,
        JsonElement? Details,
        string? IpAddress);

    public static IEndpointRouteBuilder MapAuditLogEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1").WithTags("Audit log").RequireAuthorization(StaffRoles.Auditor);

        group.MapGet("/audit-logs", ListAsync).WithName("ListAuditLog").Answers(Examples.AuditLog).MayAnswer(WrongFilter);
        group.MapGet("/audit-logs.csv", ExportAsync).WithName("ExportAuditLog")
            .AnswersFile("text/csv", Examples.AuditLogCsv).Sends(FileName("audit-log-2026-12-21.csv")).MayAnswer(WrongFilter);

        return app;
    }

    private static readonly ProblemType WrongFilter = ProblemType.InvalidField(
        "to", "The last day cannot be before the first day.", "A part of the filter is not valid. `errors` says which one and why.");

    /// <summary>Auditor: who did what, newest first</summary>
    /// <remarks>
    /// Every login and every change is written here, and nothing can change or remove an entry. All parts of the filter can be left out; the ones you give must all match.
    /// </remarks>
    /// <param name="page">The page, from 1.</param>
    /// <param name="pageSize">How many entries on a page: 20 when left out, 100 at most.</param>
    /// <returns>One page of entries.</returns>
    internal static async Task<IResult> ListAsync(
        [AsParameters] AuditLogFilter filter, int? page, int? pageSize, IValidator<AuditLogFilter> validator, IAuditLogReader reader, IMapper mapper, CancellationToken ct)
    {
        if (Problem(filter, validator) is { } problem)
        {
            return problem;
        }

        var (p, size) = PagedResult<AuditLogItem>.Clamp(page, pageSize);
        var result = await reader.ListAsync(filter, p, size, ct);
        return TypedResults.Ok(new PagedResult<AuditLogResponse>(mapper.Map<List<AuditLogResponse>>(result.Items), result.Page, result.PageSize, result.TotalCount));
    }

    /// <summary>Auditor: the same entries as a CSV file</summary>
    /// <remarks>
    /// All entries that match the filter, not only one page. The file opens in Excel, also with Bangla names. The times in it are in Bangladesh time. The export itself is written to the audit log.
    /// </remarks>
    /// <returns>The file.</returns>
    internal static async Task<IResult> ExportAsync(
        [AsParameters] AuditLogFilter filter, IValidator<AuditLogFilter> validator, ExportAuditLogHandler export, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        if (Problem(filter, validator) is { } problem)
        {
            return problem;
        }

        var entries = await export.HandleAsync(filter, ct);
        http.Response.Headers.CacheControl = "no-store";
        var today = BoardCalendar.Today(clock.GetUtcNow()).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return TypedResults.Stream(body => WriteCsvAsync(body, entries, ct), "text/csv; charset=utf-8", $"audit-log-{today}.csv");
    }

    private static async Task WriteCsvAsync(Stream body, IAsyncEnumerable<AuditLogItem> items, CancellationToken ct)
    {
        // The mark at the start tells Excel that the text is UTF-8, so Bangla names are shown correctly.
        await using var writer = new StreamWriter(body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true) { NewLine = "\r\n" };
        await writer.WriteLineAsync(Line("Time (Bangladesh)", "Name", "Email", "Action", "About", "Record", "Certificate", "Details", "IP address").AsMemory(), ct);
        await foreach (var i in items.WithCancellation(ct))
        {
            var time = i.OccurredAt.ToOffset(BoardCalendar.Offset).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            await writer.WriteLineAsync(Line(time, i.UserName, i.UserEmail, i.Action, i.EntityType, i.EntityId, i.CertificateNo, i.Details, i.IpAddress?.ToString()).AsMemory(), ct);
        }
    }

    private static string Line(params string?[] cells) => string.Join(',', cells.Select(CsvCell.Text));

    private static IResult? Problem(AuditLogFilter filter, IValidator<AuditLogFilter> validator) =>
        validator.Validate(filter) is { IsValid: false } invalid ? ApiProblems.Validation(invalid) : null;
}
