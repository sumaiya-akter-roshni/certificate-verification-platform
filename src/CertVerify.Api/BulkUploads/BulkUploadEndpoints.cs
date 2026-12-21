using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Common;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Http.Features;

namespace CertVerify.Api.BulkUploads;

/// <summary>Bulk upload of certificate drafts from an Excel or CSV file (US-11 to US-14, docs/05_API_Design.md section 2.8).</summary>
internal static class BulkUploadEndpoints
{
    private const string NotFound = "This upload does not exist.";

    public sealed record PageQuery(int? Page, int? PageSize);

    public static IEndpointRouteBuilder MapBulkUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/bulk-uploads").WithTags("Bulk uploads").RequireAuthorization();

        group.MapGet("/template", DownloadTemplate).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the Excel template for a bulk upload").Produces(StatusCodes.Status200OK, contentType: UploadTemplate.ContentType);
        group.MapPost("", UploadAsync).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: upload an .xlsx or .csv file of up to 10 MB as the body, its name in fileName. Every row is checked")
            .Accepts<Stream>("text/csv", UploadTemplate.ContentType)
            .Produces<BulkUploadSummary>(StatusCodes.Status201Created).MayAnswer(413, 422);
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
    /// requests; this one may send up to 10 MB, read into memory with that limit.
    /// </summary>
    private static async Task<IResult> UploadAsync(HttpContext http, string? fileName, UploadFileHandler handler, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = UploadFileHandler.MaxFileBytes;
        }

        var content = http.Request.ContentLength > UploadFileHandler.MaxFileBytes ? null : await ReadBodyAsync(http.Request, ct);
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

    /// <summary>Null when the body is larger than an upload may be.</summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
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
