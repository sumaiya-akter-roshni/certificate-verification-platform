using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using CertVerify.Application.BulkUploads;
using System.Globalization;
using CertVerify.Application.Common;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Http.Features;

namespace CertVerify.Api.BulkUploads;

/// <summary>Bulk upload of certificate drafts from an Excel or CSV file (US-11 to US-14, docs/05_API_Design.md section 2.8).</summary>
internal static class BulkUploadEndpoints
{
    private const string NotFound = "This upload does not exist.";

    /// <summary>A file of 10 MB arrives in seconds; a body that trickles in would hold memory for as long as it lasts.</summary>
    private static readonly TimeSpan BodyTime = TimeSpan.FromMinutes(1);

    public sealed record PageQuery(int? Page, int? PageSize);

    public static IEndpointRouteBuilder MapBulkUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/bulk-uploads").WithTags("Bulk uploads").RequireAuthorization();

        group.MapGet("/template", DownloadTemplate).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the Excel template for a bulk upload").Produces(StatusCodes.Status200OK, contentType: UploadTemplate.ContentType);
        group.MapPost("", UploadAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: upload an .xlsx or .csv file of up to 10 MB as the body, its name in fileName. Every row is checked")
            .Accepts<Stream>("text/csv", UploadTemplate.ContentType)
            .Produces<BulkUploadSummary>(StatusCodes.Status201Created).MayAnswer(408, 413, 422);
        group.MapGet("", ListAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the uploads, newest first").Produces<PagedResult<BulkUploadSummary>>();
        group.MapGet("/{id:guid}", GetAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: one upload and its counts").Produces<BulkUploadSummary>().MayAnswer(404);
        group.MapGet("/{id:guid}/errors", ErrorsAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the reason for each wrong cell, by row").Produces<PagedResult<RowError>>().MayAnswer(404);
        group.MapGet("/{id:guid}/rows", RowsAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the rows that can become drafts, by row").Produces<PagedResult<PreviewRow>>().MayAnswer(404);

        return app;
    }

    private static IResult DownloadTemplate() => Results.File(UploadTemplate.File, UploadTemplate.ContentType, UploadTemplate.FileName);

    /// <summary>
    /// The file is the whole body, so Postman and the website send it as it is. The API allows 1 MB for other
    /// requests; this one may send up to 10 MB, read into memory with that limit. Before the body is read, the
    /// <see cref="UploadGate"/> decides whether the file may be checked now.
    /// </summary>
    private static async Task<IResult> UploadAsync(
        HttpContext http, string? fileName, UploadFileHandler handler, UploadGate gate, ICurrentUser user, CancellationToken ct)
    {
        using var place = gate.TryStartCheck();
        if (place is null)
        {
            return TooMany(http, "files-being-checked", "Other files are being checked right now. Try again in a minute.", TimeSpan.FromMinutes(1));
        }

        if (gate.WaitBeforeUpload(user.UserId!.Value) is { } wait)
        {
            return TooMany(http, "too-many-uploads", $"You uploaded {gate.UploadsPerHour} files in the last hour. Try again later.", wait);
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = UploadFileHandler.MaxFileBytes;
        }

        using var bodyTime = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bodyTime.CancelAfter(BodyTime);
        byte[]? content;
        try
        {
            content = http.Request.ContentLength > UploadFileHandler.MaxFileBytes ? null : await ReadBodyAsync(http.Request, bodyTime.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return ApiProblems.Problem("upload-timeout", "The file took more than a minute to arrive. Try again.", StatusCodes.Status408RequestTimeout);
        }

        if (content is null)
        {
            return ApiProblems.FileTooLarge(UploadFileHandler.TooLargeMessage);
        }

        var result = await handler.HandleAsync(fileName, content, ct);
        return result.Status switch
        {
            UploadStatus.Done => TypedResults.Created($"/api/v1/bulk-uploads/{result.Upload!.Id}", result.Upload),
            UploadStatus.TooLarge => ApiProblems.FileTooLarge(result.Message!),
            _ => ApiProblems.Validation(new Dictionary<string, string[]> { ["file"] = [result.Message!] }),
        };
    }

    private static IResult TooMany(HttpContext http, string type, string title, TimeSpan wait)
    {
        http.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return ApiProblems.Problem(type, title, StatusCodes.Status429TooManyRequests);
    }

    /// <summary>
    /// Null when the body is larger than an upload may be. With a Content-Length the body goes into one array of that
    /// size; without one (chunked) it is counted as it comes.
    /// </summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength is { } length)
        {
            var exact = new byte[length];
            await request.Body.ReadExactlyAsync(exact, ct);
            return exact;
        }

        using var body = new MemoryStream();
        var buffer = new byte[81920];
        try
        {
            int read;
            while ((read = await request.Body.ReadAsync(buffer, ct)) > 0)
            {
                if (body.Length + read > UploadFileHandler.MaxFileBytes)
                {
                    return null;
                }

                body.Write(buffer, 0, read);
            }
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return null; // the server stopped a body without a Content-Length at the limit set above
        }

        return body.ToArray();
    }

    private static async Task<IResult> ListAsync([AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<BulkUploadSummary>.Clamp(query.Page, query.PageSize);
        return TypedResults.Ok(await reader.ListAsync(page, size, ct));
    }

    private static async Task<IResult> GetAsync(Guid id, IBulkUploadReader reader, CancellationToken ct) =>
        await reader.FindAsync(id, ct) is { } upload ? TypedResults.Ok(upload) : ApiProblems.NotFound(NotFound);

    private static async Task<IResult> ErrorsAsync(Guid id, [AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<RowError>.Clamp(query.Page, query.PageSize);
        return await reader.ListErrorsAsync(id, page, size, ct) is { } errors ? TypedResults.Ok(errors) : ApiProblems.NotFound(NotFound);
    }

    private static async Task<IResult> RowsAsync(Guid id, [AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<PreviewRow>.Clamp(query.Page, query.PageSize);
        return await reader.ListRowsAsync(id, page, size, ct) is { } rows ? TypedResults.Ok(rows) : ApiProblems.NotFound(NotFound);
    }
}
