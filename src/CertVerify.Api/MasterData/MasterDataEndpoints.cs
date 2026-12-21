using AutoMapper;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;

namespace CertVerify.Api.MasterData;

/// <summary>Lists for the draft form's dropdowns (docs/05_API_Design.md section 2.3).</summary>
internal static class MasterDataEndpoints
{
    public sealed record ExamResponse(Guid Id, string Type, short Year, string DisplayName);

    public static IEndpointRouteBuilder MapMasterDataEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1").WithTags("Master data").RequireAuthorization();

        group.MapGet("/exams", async (IMasterDataReader reader, IMapper mapper, CancellationToken ct) =>
            TypedResults.Ok(mapper.Map<IReadOnlyList<ExamResponse>>(await reader.ListExamsAsync(ct)))).WithSummary("Exams, newest first");

        group.MapGet("/institutions", async (string? search, int? page, int? pageSize, IMasterDataReader reader, CancellationToken ct) =>
        {
            var (p, size) = PagedResult<InstitutionItem>.Clamp(page, pageSize);
            return TypedResults.Ok(await reader.SearchInstitutionsAsync(search, p, size, ct));
        }).WithSummary("Active institutions; search by name or EIIN");

        return app;
    }
}
