using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Common;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Http.Features;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.BulkUploads;

/// <summary>Bulk upload of certificate drafts from an Excel or CSV file (US-11 to US-14, docs/05_API_Design.md section 2.8).</summary>
internal static class BulkUploadEndpoints
{
    private const string NotFound = "This upload does not exist.";

    /// <summary>A file of 10 MB arrives in seconds; a body that trickles in would hold memory for as long as it lasts.</summary>
    private static readonly TimeSpan BodyTime = TimeSpan.FromMinutes(1);

    /// <summary>Which part of a list.</summary>
    /// <param name="Page">The page, from 1.</param>
    /// <param name="PageSize">How many entries on a page: 20 when left out, 100 at most.</param>
    public sealed record PageQuery(int? Page, int? PageSize);

    /// <summary>What happened to the drafts of a file.</summary>
    /// <param name="Submitted">How many drafts were sent for approval now.</param>
    public sealed record SubmittedResponse(int Submitted);

    public static IEndpointRouteBuilder MapBulkUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/bulk-uploads").WithTags("Bulk uploads").RequireAuthorization();
        var uploadsPerHour = app.ServiceProvider.GetRequiredService<UploadGate>().UploadsPerHour;

        group.MapGet("/template", DownloadTemplate).WithName("GetUploadTemplate").RequireAuthorization(StaffRoles.Issuer)
            .AnswersFile(UploadTemplate.ContentType).Sends(FileName(UploadTemplate.FileName));
        group.MapPost("", UploadAsync).WithName("UploadFile").RequireAuthorization(StaffRoles.Issuer)
            .TakesFile($"Each person can upload {uploadsPerHour} files an hour. A file that is refused counts too.\n\n{Columns}", Examples.UploadedCsv, "text/csv", UploadTemplate.ContentType)
            .Answers(Examples.CheckedUpload, StatusCodes.Status201Created).Sends(Location($"/api/v1/bulk-uploads/{Examples.CheckedUpload.Id}"))
            .MayAnswer(
                ProblemType.UploadTimeout, ProblemType.FileTooLarge,
                ProblemType.InvalidField("file", "The file has no column RollNo.", "The file as a whole cannot be used, so nothing is saved. `errors.file` says why."),
                ProblemType.FilesBeingChecked, TooManyUploads(uploadsPerHour));
        group.MapGet("", ListAsync).WithName("ListUploads").RequireAuthorization(StaffRoles.Issuer).Answers(Examples.Uploads);
        group.MapGet("/{id:guid}", GetAsync).WithName("GetUpload").RequireAuthorization(StaffRoles.Issuer).Answers(Examples.ImportedUpload).MayAnswer(NoUpload);
        group.MapGet("/{id:guid}/errors", ErrorsAsync).WithName("ListUploadErrors").RequireAuthorization(StaffRoles.Issuer).Answers(Examples.WrongCells).MayAnswer(NoUpload);
        group.MapGet("/{id:guid}/errors.csv", ErrorReportAsync).WithName("GetUploadErrorReport").RequireAuthorization(StaffRoles.Issuer)
            .AnswersFile("text/csv", Examples.ErrorReport).Sends(FileName("results-errors.csv")).MayAnswer(NoUpload);
        group.MapGet("/{id:guid}/rows", RowsAsync).WithName("ListUploadRows").RequireAuthorization(StaffRoles.Issuer).Answers(Examples.ValidRows).MayAnswer(NoUpload);
        group.MapPost("/{id:guid}/import", ImportAsync).WithName("ImportUpload").RequireAuthorization(StaffRoles.Issuer)
            .Answers(Examples.ImportingUpload, StatusCodes.Status202Accepted).Sends(Location($"/api/v1/bulk-uploads/{Examples.ImportingUpload.Id}"))
            .MayAnswer(
                NotUploader.When(NotUploader.Meaning, "Only the person who uploaded this file can import it."), NoUpload,
                ProblemType.InvalidStatus.When("It is being imported, was imported already, or has no valid row.", "This file was imported already."));
        group.MapPost("/{id:guid}/submit", SubmitAsync).WithName("SubmitUpload").RequireAuthorization(StaffRoles.Issuer)
            .Answers(Examples.Submitted)
            .MayAnswer(NotUploader, NoUpload, ProblemType.InvalidStatus.When("The import is not finished.", "The import of this file has not finished."));
        group.MapGet("/batches", BatchesAsync).WithName("ListBatches").RequireAuthorization(StaffRoles.Approver).Answers(Examples.Batches);
        group.MapPost("/{id:guid}/approve", ApproveAsync).WithName("ApproveBatch").RequireAuthorization(StaffRoles.Approver)
            .Answers(Examples.RunningApproval, StatusCodes.Status202Accepted).Sends(Location($"/api/v1/bulk-uploads/{Examples.RunningApproval.BulkUploadId}/approval"))
            .MayAnswer(NoUpload, ProblemType.InvalidStatus.When(
                "It is being approved already, nothing is waiting, or you created every waiting certificate yourself.", "No certificate of this batch is waiting for approval."));
        group.MapGet("/{id:guid}/approval", ApprovalAsync).WithName("GetBatchApproval").RequireAuthorization(StaffRoles.Approver)
            .Answers(Examples.FinishedApproval)
            .MayAnswer(ProblemType.NotFound.When("No upload has this id, or nobody approved the whole file yet.", NotApproved));

        return app;
    }

    /// <summary>The same words as in the Help sheet of the template.</summary>
    private static string Columns =>
        "The columns:\n\n| Column | What to enter | Example |\n|---|---|---|\n"
        + string.Join('\n', UploadColumns.All.Select(column => $"| `{column.Name}` | {column.Rule} | {column.Example} |"));

    private const string NotApproved = "This batch has not been approved yet.";
    private static readonly ProblemType NoUpload = ProblemType.NotFound.When("No upload has this id.", NotFound);
    private static readonly ProblemType NotUploader = ProblemType.NotCreator.When(
        "Somebody else uploaded this file. Only that person may do this.", "Only the person who uploaded this file can send its drafts.");

    /// <summary>Issuer: the Excel template</summary>
    /// <remarks>
    /// Fill in the first sheet, `Certificates`: one row for each student. The sheet `Example` shows a filled-in row, and the sheet `Help` says what each column takes. Only the first sheet is read later.
    /// </remarks>
    /// <returns>An .xlsx file.</returns>
    internal static IResult DownloadTemplate() => Results.File(UploadTemplate.File, UploadTemplate.ContentType, UploadTemplate.FileName);

    // The API allows 1 MB for other requests; this one may send up to 10 MB, read into memory with that limit.
    // Before the body is read, the UploadGate decides whether the file may be checked now. [Required] is for the
    // description only: nothing checks it, so a missing name gets the same answer as a wrong one.

    /// <summary>Issuer: upload a file with many drafts</summary>
    /// <remarks>
    /// The body is the file itself, not a form: `.xlsx` or `.csv`, up to 10 MB and 10,000 rows. The first row holds the headings of the template (`GET /api/v1/bulk-uploads/template`), in any order.
    ///
    /// Every row is checked by the same rules as a draft typed by hand: for example, the exam cannot be in a future year, and the institute must be active. No draft is made yet, and the file itself is not kept. The next steps:
    ///
    /// 1. Look at the wrong cells with `GET /api/v1/bulk-uploads/{id}/errors`, and at the valid rows with `GET /api/v1/bulk-uploads/{id}/rows`.
    /// 2. Make the drafts with `POST /api/v1/bulk-uploads/{id}/import`, or correct the file and upload it again.
    /// 3. Send all drafts for approval with `POST /api/v1/bulk-uploads/{id}/submit`.
    /// </remarks>
    /// <param name="http">The file itself.</param>
    /// <param name="fileName" example="results.csv">The name of the file. Its ending says how to read it: .xlsx or .csv.</param>
    /// <returns>The file is checked. The counts say how many rows are valid.</returns>
    internal static async Task<IResult> UploadAsync(
        HttpContext http, [Required] string? fileName, UploadFileHandler handler, UploadGate gate, ICurrentUser user, CancellationToken ct)
    {
        using var place = gate.TryStartCheck();
        if (place is null)
        {
            return TooMany(http, ProblemType.FilesBeingChecked, TimeSpan.FromMinutes(1));
        }

        if (gate.WaitBeforeUpload(user.UserId!.Value) is { } wait)
        {
            return TooMany(http, TooManyUploads(gate.UploadsPerHour), wait);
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
            return ApiProblems.Problem(ProblemType.UploadTimeout);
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

    private static ProblemType TooManyUploads(int perHour) => ProblemType.TooManyUploads.When(
        $"You uploaded {perHour} files in the last hour. Files that were refused count too.", $"You uploaded {perHour} files in the last hour. Try again later.");

    private static IResult TooMany(HttpContext http, ProblemType problem, TimeSpan wait)
    {
        http.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return ApiProblems.Problem(problem);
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

    /// <summary>Issuer: the uploaded files, newest first</summary>
    /// <remarks>
    /// The files of all Issuers, with their counts.
    /// </remarks>
    /// <returns>One page of uploads.</returns>
    internal static async Task<IResult> ListAsync([AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<BulkUploadSummary>.Clamp(query.Page, query.PageSize);
        return TypedResults.Ok(await reader.ListAsync(page, size, ct));
    }

    /// <summary>Issuer: one upload and its counts</summary>
    /// <remarks>
    /// While the file is being imported, ask every second or two: `importedRows` and `skippedRows` grow until together they are as many as `validRows`.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The upload as it is now.</returns>
    internal static async Task<IResult> GetAsync(Guid id, IBulkUploadReader reader, CancellationToken ct) =>
        await reader.FindAsync(id, ct) is { } upload ? TypedResults.Ok(upload) : ApiProblems.NotFound(NotFound);

    /// <summary>Issuer: every wrong cell, with the reason</summary>
    /// <remarks>
    /// In the order of the rows. The check of a file keeps the first 10,000 reasons, but `invalidRows` counts every wrong row. After the import, the rows it left out are here too.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>One page of wrong cells.</returns>
    internal static async Task<IResult> ErrorsAsync(Guid id, [AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<RowError>.Clamp(query.Page, query.PageSize);
        return await reader.ListErrorsAsync(id, page, size, ct) is { } errors ? TypedResults.Ok(errors) : ApiProblems.NotFound(NotFound);
    }

    /// <summary>Issuer: the valid rows</summary>
    /// <remarks>
    /// What will become drafts, in the order of the rows. The import removes them from here one after the other.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>One page of rows.</returns>
    internal static async Task<IResult> RowsAsync(Guid id, [AsParameters] PageQuery query, IBulkUploadReader reader, CancellationToken ct)
    {
        var (page, size) = PagedResult<PreviewRow>.Clamp(query.Page, query.PageSize);
        return await reader.ListRowsAsync(id, page, size, ct) is { } rows ? TypedResults.Ok(rows) : ApiProblems.NotFound(NotFound);
    }

    /// <summary>Issuer: make drafts of the valid rows</summary>
    /// <remarks>
    /// Only for the person who uploaded the file. The answer comes at once, and the work goes on in the background. Follow it with `GET /api/v1/bulk-uploads/{id}`.
    ///
    /// A row is left out when its roll number was used, or its institute was closed, after the upload. When the import stops with `Failed`, start it again: it goes on with the rows that are left.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The import has started.</returns>
    internal static async Task<IResult> ImportAsync(Guid id, StartImportHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == UploadActionStatus.Done
            ? TypedResults.Accepted($"/api/v1/bulk-uploads/{id}", result.Upload)
            : Refused(result.Status, result.Message);
    }

    /// <summary>Issuer: send all drafts of the file for approval</summary>
    /// <remarks>
    /// Only for the person who uploaded the file, and only after the import. Drafts that were already sent or deleted one by one stay as they are.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The drafts are sent.</returns>
    internal static async Task<IResult> SubmitAsync(Guid id, SubmitUploadHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == UploadActionStatus.Done ? TypedResults.Ok(new SubmittedResponse(result.Submitted)) : Refused(result.Status, result.Message);
    }

    /// <summary>Approver: the files with certificates that wait for approval</summary>
    /// <remarks>
    /// The newest comes first. A file is also here while all of it is being approved.
    /// </remarks>
    /// <returns>One page of files.</returns>
    internal static async Task<IResult> BatchesAsync([AsParameters] PageQuery query, IBatchApprovalReader reader, ICurrentUser user, CancellationToken ct)
    {
        var (page, size) = PagedResult<BatchSummary>.Clamp(query.Page, query.PageSize);
        return TypedResults.Ok(await reader.ListAsync(user.UserId!.Value, page, size, ct));
    }

    /// <summary>Approver: approve every waiting certificate of the file</summary>
    /// <remarks>
    /// Each certificate gets its own number, signature and ledger entry. The answer comes at once, and the work goes on in the background. Follow it with `GET /api/v1/bulk-uploads/{id}/approval`.
    ///
    /// Certificates that you created are left for another Approver, and `skippedRows` counts them. A certificate that is sent for approval after the start waits for the next time.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The approval has started.</returns>
    internal static async Task<IResult> ApproveAsync(Guid id, StartBatchApprovalHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.Status == UploadActionStatus.Done
            ? TypedResults.Accepted($"/api/v1/bulk-uploads/{id}/approval", result.Approval)
            : Refused(result.Status, result.Message);
    }

    /// <summary>Approver: how far the approval of the file is</summary>
    /// <remarks>
    /// The newest one, when the file was approved more than once. Ask every second or two until `status` is `Completed` or `Failed`.
    ///
    /// It stops with `Failed` when a certificate could not be approved 3 times in a row, or when the person who started it may not approve any more. What is approved stays approved, and an Approver can start it again for the rest. The reason is in the audit log, under `ApproveBatchFailed`.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The approval as it is now.</returns>
    internal static async Task<IResult> ApprovalAsync(Guid id, IBatchApprovalReader approvals, IBulkUploadReader uploads, CancellationToken ct)
    {
        if (await approvals.LatestAsync(id, ct) is { } approval)
        {
            return TypedResults.Ok(approval);
        }

        return ApiProblems.NotFound(await uploads.FindAsync(id, ct) is null ? NotFound : NotApproved);
    }

    private static IResult Refused(UploadActionStatus status, string? message) => status switch
    {
        UploadActionStatus.NotFound => ApiProblems.NotFound(NotFound),
        UploadActionStatus.NotUploader => ApiProblems.NotCreator(message!),
        _ => ApiProblems.InvalidStatus(message!),
    };

    // As Excel opens it: UTF-8 with its mark, so Bangla shows, and every text cell through CsvCell, so none runs as a formula.

    /// <summary>Issuer: every wrong cell, as a CSV file</summary>
    /// <remarks>
    /// The same reasons as in `GET /api/v1/bulk-uploads/{id}/errors`, all in one file. It opens in Excel, also with Bangla names.
    /// </remarks>
    /// <param name="id">The `id` of the upload, from the list.</param>
    /// <returns>The file.</returns>
    internal static async Task<IResult> ErrorReportAsync(Guid id, IBulkUploadReader reader, HttpContext http, CancellationToken ct)
    {
        if (await reader.FindAsync(id, ct) is not { } upload)
        {
            return ApiProblems.NotFound(NotFound);
        }

        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Stream(
            async body =>
            {
                await using var writer = new StreamWriter(body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true) { NewLine = "\r\n" };
                await writer.WriteLineAsync("Row,Column,Reason".AsMemory(), ct);
                await foreach (var error in reader.AllErrorsAsync(id, ct))
                {
                    var line = string.Create(CultureInfo.InvariantCulture, $"{error.RowNumber},{CsvCell.Text(error.Column)},{CsvCell.Text(error.Message)}");
                    await writer.WriteLineAsync(line.AsMemory(), ct);
                }
            },
            "text/csv; charset=utf-8",
            ReportName(upload.FileName));
    }

    /// <summary>The name of the upload without its extension, and only letters a file name may have on Windows.</summary>
    private static string ReportName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName.Replace('\\', '/'));
        var safe = new string(name.Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c, StringComparison.Ordinal) ? '_' : c).ToArray()).Trim();
        return (safe.Length == 0 ? "upload" : safe) + "-errors.csv";
    }
}
