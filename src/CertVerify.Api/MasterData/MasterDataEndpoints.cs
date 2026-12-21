using CertVerify.Api.Setup;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Users;

namespace CertVerify.Api.MasterData;

/// <summary>Exams and institutions (docs/05_API_Design.md section 2.3).</summary>
internal static class MasterDataEndpoints
{
    public sealed record ExamResponse(Guid Id, string Type, short Year, string DisplayName);

    public static IEndpointRouteBuilder MapMasterDataEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1").WithTags("Master data").RequireAuthorization();

        group.MapGet("/exams", async (IMasterDataReader reader, IMapper mapper, CancellationToken ct) =>
            TypedResults.Ok(mapper.Map<IReadOnlyList<ExamResponse>>(await reader.ListExamsAsync(ct)))).WithSummary("Exams, newest first");

        group.MapGet("/institutions", async (string? search, bool? includeInactive, int? page, int? pageSize, IMasterDataReader reader, CancellationToken ct) =>
        {
            var (p, size) = PagedResult<InstitutionItem>.Clamp(page, pageSize);
            return TypedResults.Ok(await reader.SearchInstitutionsAsync(search, includeInactive ?? false, p, size, ct));
        }).WithSummary("Active institutions; search by name or EIIN. includeInactive also gives the closed ones");

        group.MapPost("/exams", AddExamAsync).RequireAuthorization(StaffRoles.SuperAdmin).WithSummary("Super Admin: a new exam year").Produces<ExamResponse>(StatusCodes.Status201Created).MayAnswer(409, 422);
        group.MapPost("/institutions", AddInstitutionAsync).RequireAuthorization(StaffRoles.SuperAdmin).WithSummary("Super Admin: a new institute").Produces<InstitutionItem>(StatusCodes.Status201Created).MayAnswer(409, 422);
        group.MapPatch("/institutions/{id:guid}", ChangeInstitutionAsync).RequireAuthorization(StaffRoles.SuperAdmin).WithSummary("Super Admin: close an institute or open it again").Produces<InstitutionItem>().MayAnswer(404, 422);

        return app;
    }

    private static async Task<IResult> AddExamAsync(ExamFields fields, ManageMasterDataHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.AddExamAsync(fields, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Created("/api/v1/exams", mapper.Map<ExamResponse>(result.Item)) : Failure(result);
    }

    private static async Task<IResult> AddInstitutionAsync(InstitutionFields fields, ManageMasterDataHandler handler, CancellationToken ct)
    {
        var result = await handler.AddInstitutionAsync(fields, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Created($"/api/v1/institutions?search={result.Item!.Eiin}", result.Item) : Failure(result);
    }

    private static async Task<IResult> ChangeInstitutionAsync(Guid id, InstitutionChange change, ManageMasterDataHandler handler, CancellationToken ct)
    {
        var result = await handler.ChangeInstitutionAsync(id, change, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Ok(result.Item) : Failure(result);
    }

    private static IResult Failure<T>(MasterDataResult<T> result) where T : class => result.Status switch
    {
        MasterDataStatus.Invalid => ApiProblems.Validation(result.Errors!),
        MasterDataStatus.NotFound => ApiProblems.NotFound(result.Message!),
        MasterDataStatus.AlreadyExists => ApiProblems.Problem("already-exists", result.Message!, StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };
}
