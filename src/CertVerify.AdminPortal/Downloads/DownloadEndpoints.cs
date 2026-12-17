using CertVerify.AdminPortal.Api;

namespace CertVerify.AdminPortal.Downloads;

/// <summary>
/// The browser cannot call the API itself (the API token stays in the portal), so the portal fetches the
/// QR and PDF as the signed-in user and passes them on.
/// </summary>
internal static class DownloadEndpoints
{
    public static void MapCertificateDownloads(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/certificates/{id:guid}").RequireAuthorization();

        group.MapGet("/qr.png", (Guid id, int? size, StaffApi api, HttpContext http) =>
            PassOnAsync(api, $"api/v1/certificates/{id}/qr.png?size={size ?? 600}", http));

        group.MapGet("/certificate.pdf", (Guid id, StaffApi api, HttpContext http) =>
            PassOnAsync(api, $"api/v1/certificates/{id}/certificate.pdf", http));
    }

    private static async Task<IResult> PassOnAsync(StaffApi api, string path, HttpContext http)
    {
        var download = await api.DownloadAsync(path, http.RequestAborted);
        http.Response.Headers.CacheControl = "no-store";
        return download.Succeeded
            ? Results.File(download.Content, download.ContentType, download.FileName)
            : Results.Text(download.Message ?? "The file could not be made.", "text/plain", statusCode: download.StatusCode);
    }
}
