using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Domain.Users;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.MasterData;

/// <summary>Exams and institutions (docs/05_API_Design.md section 2.3).</summary>
internal static class MasterDataEndpoints
{
    /// <summary>An exam of one year.</summary>
    /// <param name="Id">The id of the exam. A draft names it in `examId`.</param>
    /// <param name="Type">`SSC` or `HSC`.</param>
    /// <param name="Year">The year of the exam.</param>
    /// <param name="DisplayName">The name to show, for example `SSC 2026`.</param>
    public sealed record ExamResponse(Guid Id, string Type, short Year, string DisplayName);

    public static IEndpointRouteBuilder MapMasterDataEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1").WithTags("Master data").RequireAuthorization();

        group.MapGet("/exams", ListExamsAsync).WithName("ListExams").Answers(Examples.Exams);
        group.MapPost("/exams", AddExamAsync).WithName("AddExam").RequireAuthorization(StaffRoles.SuperAdmin)
            .Takes(Examples.NewExam).Answers(Examples.AddedExam, StatusCodes.Status201Created).Sends(Location("/api/v1/exams"))
            .MayAnswer(ProblemType.AlreadyExists.When("This exam is in the list already."), ProblemType.InvalidField("year", "The year is from 1990 to next year."));
        group.MapGet("/institutions", ListInstitutionsAsync).WithName("ListInstitutions").Answers(Examples.Institutes);
        group.MapPost("/institutions", AddInstitutionAsync).WithName("AddInstitution").RequireAuthorization(StaffRoles.SuperAdmin)
            .Takes(Examples.NewInstitute).Answers(Examples.Institute, StatusCodes.Status201Created).Sends(Location($"/api/v1/institutions?search={Examples.Institute.Eiin}"))
            .MayAnswer(
                ProblemType.AlreadyExists.When("An institute with this EIIN is in the list already.", $"There is already an institute with EIIN {Examples.Institute.Eiin}."),
                ProblemType.InvalidField("eiin", "The EIIN has 6 digits."));
        group.MapPatch("/institutions/{id:guid}", ChangeInstitutionAsync).WithName("ChangeInstitution").RequireAuthorization(StaffRoles.SuperAdmin)
            .Takes(Examples.CloseInstitute).Answers(Examples.ClosedInstitute)
            .MayAnswer(
                ProblemType.NotFound.When("No institute has this id.", "This institute does not exist."),
                ProblemType.InvalidField("isActive", "Say if the institute is active.", "`isActive` is missing."));

        return app;
    }

    /// <summary>All exams, newest first</summary>
    /// <remarks>
    /// A draft names its exam by the `id` from here.
    /// </remarks>
    /// <returns>Every exam. The list is short, so it has no pages.</returns>
    internal static async Task<IResult> ListExamsAsync(IMasterDataReader reader, IMapper mapper, CancellationToken ct) =>
        TypedResults.Ok(mapper.Map<IReadOnlyList<ExamResponse>>(await reader.ListExamsAsync(ct)));

    /// <summary>Search the schools and colleges</summary>
    /// <remarks>
    /// In the order of their names. A draft names its institute by the `id` from here, and the institute must be active.
    /// </remarks>
    /// <param name="search">Part of the name or of the EIIN.</param>
    /// <param name="includeInactive">True: the closed ones too. Without it, only active ones.</param>
    /// <param name="page">The page, from 1.</param>
    /// <param name="pageSize">How many institutes on a page: 20 when left out, 100 at most.</param>
    /// <returns>One page of institutes.</returns>
    internal static async Task<IResult> ListInstitutionsAsync(
        string? search, bool? includeInactive, int? page, int? pageSize, IMasterDataReader reader, CancellationToken ct)
    {
        var (p, size) = PagedResult<InstitutionItem>.Clamp(page, pageSize);
        return TypedResults.Ok(await reader.SearchInstitutionsAsync(search, includeInactive ?? false, p, size, ct));
    }

    /// <summary>Super Admin: add an exam</summary>
    /// <remarks>
    /// An exam cannot be changed or removed later, because its name is part of what is signed.
    /// </remarks>
    /// <param name="fields">Which exam, and which year.</param>
    /// <returns>The exam is in the list.</returns>
    internal static async Task<IResult> AddExamAsync(ExamFields fields, ManageMasterDataHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.AddExamAsync(fields, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Created("/api/v1/exams", mapper.Map<ExamResponse>(result.Item)) : Failure(result);
    }

    /// <summary>Super Admin: add a school or college</summary>
    /// <remarks>
    /// Check the name and the EIIN well: they cannot be changed later, because they are part of what is signed.
    /// </remarks>
    /// <param name="fields">Which institute it is.</param>
    /// <returns>The institute is in the list.</returns>
    internal static async Task<IResult> AddInstitutionAsync(InstitutionFields fields, ManageMasterDataHandler handler, CancellationToken ct)
    {
        var result = await handler.AddInstitutionAsync(fields, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Created($"/api/v1/institutions?search={result.Item!.Eiin}", result.Item) : Failure(result);
    }

    /// <summary>Super Admin: close an institute, or open it again</summary>
    /// <remarks>
    /// New drafts cannot name a closed institute. The certificates it already has stay valid.
    /// </remarks>
    /// <param name="id">The `id` of the institute, from the list.</param>
    /// <param name="change">Whether it is active.</param>
    /// <returns>The institute as it is now.</returns>
    internal static async Task<IResult> ChangeInstitutionAsync(Guid id, InstitutionChange change, ManageMasterDataHandler handler, CancellationToken ct)
    {
        var result = await handler.ChangeInstitutionAsync(id, change, ct);
        return result.Status == MasterDataStatus.Done ? TypedResults.Ok(result.Item) : Failure(result);
    }

    private static IResult Failure<T>(MasterDataResult<T> result) where T : class => result.Status switch
    {
        MasterDataStatus.Invalid => ApiProblems.Validation(result.Errors!),
        MasterDataStatus.NotFound => ApiProblems.NotFound(result.Message!),
        MasterDataStatus.AlreadyExists => ApiProblems.Problem(ProblemType.AlreadyExists, result.Message),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };
}
