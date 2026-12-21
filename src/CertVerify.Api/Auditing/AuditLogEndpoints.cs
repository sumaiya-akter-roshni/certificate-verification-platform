using System.Globalization;
using System.Text;
using System.Text.Json;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Users;
using FluentValidation;

namespace CertVerify.Api.Auditing;

/// <summary>US-24: read, filter and export the audit log (docs/05_API_Design.md section 2.6). There is no way to change it.</summary>
internal static class AuditLogEndpoints
{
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

        group.MapGet("/audit-logs", ListAsync).WithSummary("Auditor: who did what, newest first. Days are in Bangladesh time").Produces<PagedResult<AuditLogResponse>>();
        group.MapGet("/audit-logs.csv", ExportAsync).WithSummary("Auditor: the same entries as a CSV file").Produces(StatusCodes.Status200OK, contentType: "text/csv");

        return app;
    }

    private static async Task<IResult> ListAsync(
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

    private static async Task<IResult> ExportAsync(
        [AsParameters] AuditLogFilter filter, IValidator<AuditLogFilter> validator, IAuditLogReader reader, IAuditLog audit, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        if (Problem(filter, validator) is { } problem)
        {
            return problem;
        }

        await audit.WriteAsync(new AuditEntry(AuditActions.Export, AuditEntities.AuditLog, Details: filter), ct);
        http.Response.Headers.CacheControl = "no-store";
        var today = BoardCalendar.Today(clock.GetUtcNow()).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return TypedResults.Stream(body => WriteCsvAsync(body, reader.ReadAllAsync(filter, ct), ct), "text/csv; charset=utf-8", $"audit-log-{today}.csv");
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

    private static IResult? Problem(AuditLogFilter filter, IValidator<AuditLogFilter> validator)
    {
        var result = validator.Validate(filter);
        return result.IsValid
            ? null
            : ApiProblems.Validation(result.Errors
                .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
    }
}
