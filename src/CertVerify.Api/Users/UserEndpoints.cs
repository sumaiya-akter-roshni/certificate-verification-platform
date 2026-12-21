using CertVerify.Api.Setup;
using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Application.Common;
using CertVerify.Application.Users;
using CertVerify.Domain.Users;

namespace CertVerify.Api.Users;

/// <summary>US-01: staff accounts (docs/05_API_Design.md section 2.2).</summary>
internal static class UserEndpoints
{
    public sealed record StaffResponse(
        Guid Id, string FullName, string Email, IReadOnlyList<string> Roles, StaffState State, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt);

    /// <param name="InviteToken">For the invited person only. It sets the password once and is never shown again.</param>
    public sealed record InviteResponse(Guid Id, string InviteToken, DateTimeOffset ExpiresAt);

    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users").WithTags("Staff accounts").RequireAuthorization(StaffRoles.SuperAdmin);

        group.MapGet("", ListAsync).WithSummary("Super Admin: staff by name").Produces<PagedResult<StaffResponse>>();
        group.MapPost("", InviteAsync).WithSummary("Super Admin: new account. Give the invite token to the person").Produces<InviteResponse>(StatusCodes.Status201Created).MayAnswer(409, 422);
        group.MapPatch("/{id:guid}", ChangeAsync).WithSummary("Super Admin: change the roles, or switch the account off or on").Produces<StaffResponse>().MayAnswer(404, 409, 422);
        group.MapPost("/{id:guid}/invite", InviteAgainAsync).WithSummary("Super Admin: new invitation for a lost password or phone. Ends every session").Produces<InviteResponse>().MayAnswer(404, 409);

        return app;
    }

    private static async Task<IResult> ListAsync(int? page, int? pageSize, IStaffAccounts accounts, IMapper mapper, CancellationToken ct)
    {
        var (p, size) = PagedResult<StaffMember>.Clamp(page, pageSize);
        var staff = await accounts.ListAsync(p, size, ct);
        return TypedResults.Ok(new PagedResult<StaffResponse>(mapper.Map<List<StaffResponse>>(staff.Items), staff.Page, staff.PageSize, staff.TotalCount));
    }

    private static async Task<IResult> InviteAsync(StaffFields fields, ManageStaffHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        var result = await handler.InviteAsync(fields, ct);
        NoStore(http);
        return result.Status == StaffStatus.Done
            ? TypedResults.Created($"/api/v1/users/{result.Invite!.Id}", mapper.Map<InviteResponse>(result.Invite))
            : Failure(result);
    }

    private static async Task<IResult> ChangeAsync(Guid id, StaffChange change, ManageStaffHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.ChangeAsync(id, change, ct);
        return result.Status == StaffStatus.Done ? TypedResults.Ok(mapper.Map<StaffResponse>(result.Member)) : Failure(result);
    }

    private static async Task<IResult> InviteAgainAsync(Guid id, ManageStaffHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        var result = await handler.InviteAgainAsync(id, ct);
        NoStore(http);
        return result.Status == StaffStatus.Done ? TypedResults.Ok(mapper.Map<InviteResponse>(result.Invite)) : Failure(result);
    }

    private static void NoStore(HttpContext http) => http.Response.Headers.CacheControl = "no-store";

    private static IResult Failure(StaffResult result) => result.Status switch
    {
        StaffStatus.Invalid => ApiProblems.Validation(result.Errors!),
        StaffStatus.NotFound => ApiProblems.NotFound("This account does not exist."),
        StaffStatus.EmailTaken => ApiProblems.Problem("email-taken", "This email address already has an account.", StatusCodes.Status409Conflict),
        StaffStatus.OwnAccount => ApiProblems.Problem("own-account", "You cannot change your own account. Ask another Super Admin.", StatusCodes.Status409Conflict),
        StaffStatus.SwitchedOff => ApiProblems.InvalidStatus("This account is switched off. Switch it on first."),
        StaffStatus.NotAllowed => ApiProblems.Problem("not-allowed", "You are no Super Admin any more.", StatusCodes.Status403Forbidden),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };
}
