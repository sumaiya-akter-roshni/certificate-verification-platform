using CertVerify.Domain.Users;

namespace CertVerify.Api.BulkUploads;

/// <summary>Bulk upload of certificate drafts from an Excel or CSV file (US-11 to US-14).</summary>
internal static class BulkUploadEndpoints
{
    public static IEndpointRouteBuilder MapBulkUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/bulk-uploads").WithTags("Bulk uploads").RequireAuthorization();

        group.MapGet("/template", DownloadTemplate).RequireAuthorization(StaffRoles.Issuer)
            .WithSummary("Issuer: the Excel template for a bulk upload").Produces(StatusCodes.Status200OK, contentType: UploadTemplate.ContentType);

        return app;
    }

    private static IResult DownloadTemplate() => Results.File(UploadTemplate.Create(), UploadTemplate.ContentType, UploadTemplate.FileName);
}
