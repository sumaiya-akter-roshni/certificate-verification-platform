using AutoMapper;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Application.Common;
using CertVerify.Application.Users;
using CertVerify.Domain.Users;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.Users;

/// <summary>US-01: staff accounts (docs/05_API_Design.md section 2.2).</summary>
internal static class UserEndpoints
{
    /// <summary>A staff account.</summary>
    /// <param name="Id">The id of the account.</param>
    /// <param name="FullName">The name of the person.</param>
    /// <param name="Email">The email address they sign in with.</param>
    /// <param name="Roles">What they may do: `SuperAdmin`, `Issuer`, `Approver` or `Auditor`, one or more.</param>
    /// <param name="State">Whether the account works.</param>
    /// <param name="CreatedAt">When it was made.</param>
    /// <param name="LastLoginAt">The last login. Null when there was none.</param>
    public sealed record StaffResponse(
        Guid Id, string FullName, string Email, IReadOnlyList<string> Roles, StaffState State, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt);

    /// <summary>An invitation for one person.</summary>
    /// <param name="Id">The id of the account.</param>
    /// <param name="InviteToken">For the invited person only: whoever has it can set the password. It works once and is never shown again.</param>
    /// <param name="ExpiresAt">Until when it works: 3 days from now.</param>
    public sealed record InviteResponse(Guid Id, string InviteToken, DateTimeOffset ExpiresAt);

    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users").WithTags("Staff accounts").RequireAuthorization(StaffRoles.SuperAdmin);

        group.MapGet("", ListAsync).WithName("ListStaff").Answers(Examples.AllStaff);
        group.MapPost("", InviteAsync).WithName("InviteStaff")
            .Takes(Examples.NewStaff).Answers(Examples.Invitation, StatusCodes.Status201Created).Sends(Location($"/api/v1/users/{Examples.Invitation.Id}", "The address of the account, to change it later."))
            .MayAnswer(ProblemType.EmailTaken, ProblemType.InvalidField("roles", "Choose at least one role."));
        group.MapPatch("/{id:guid}", ChangeAsync).WithName("ChangeStaff")
            .Takes(Examples.NewRoles).Answers(Examples.Staff)
            .MayAnswer(ProblemType.NotAllowed, NoAccount, ProblemType.OwnAccount, ProblemType.InvalidField("roles", "Choose at least one role."));
        group.MapPost("/{id:guid}/invite", InviteAgainAsync).WithName("InviteStaffAgain")
            .Answers(Examples.Invitation)
            .MayAnswer(ProblemType.NotAllowed, NoAccount, ProblemType.OwnAccount, SwitchedOff);

        return app;
    }

    private static readonly ProblemType NoAccount = ProblemType.NotFound.When("No account has this id.", "This account does not exist.");
    private static readonly ProblemType SwitchedOff = ProblemType.InvalidStatus.When("The account is switched off.", "This account is switched off. Switch it on first.");

    /// <summary>Super Admin: all staff accounts, by name</summary>
    /// <remarks>
    /// Also the accounts that are switched off, and people who were invited but have no password yet: see `state`.
    /// </remarks>
    /// <param name="page">The page, from 1.</param>
    /// <param name="pageSize">How many accounts on a page: 20 when left out, 100 at most.</param>
    /// <returns>One page of accounts.</returns>
    internal static async Task<IResult> ListAsync(int? page, int? pageSize, IStaffAccounts accounts, IMapper mapper, CancellationToken ct)
    {
        var (p, size) = PagedResult<StaffMember>.Clamp(page, pageSize);
        var staff = await accounts.ListAsync(p, size, ct);
        return TypedResults.Ok(new PagedResult<StaffResponse>(mapper.Map<List<StaffResponse>>(staff.Items), staff.Page, staff.PageSize, staff.TotalCount));
    }

    /// <summary>Super Admin: a new account, with an invitation</summary>
    /// <remarks>
    /// The answer holds the invite token, which nobody can read again later. Send it to that person over a safe way, as the link `/staff/invite/#` followed by the token. They set their own password with it (`POST /api/v1/auth/invite/accept`).
    /// </remarks>
    /// <param name="fields">Who it is, and what they may do.</param>
    /// <returns>The account is there, and this is its invitation.</returns>
    internal static async Task<IResult> InviteAsync(StaffFields fields, ManageStaffHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        var result = await handler.InviteAsync(fields, ct);
        NoStore(http);
        return result.Status == StaffStatus.Done
            ? TypedResults.Created($"/api/v1/users/{result.Invite!.Id}", mapper.Map<InviteResponse>(result.Invite))
            : Failure(result);
    }

    /// <summary>Super Admin: change the roles, or switch the account off or on</summary>
    /// <remarks>
    /// Send only what should change. An account is never deleted, because the audit log names it; switch it off instead. Then all its sessions end at once.
    ///
    /// You cannot change your own account.
    /// </remarks>
    /// <param name="id">The `id` of the account, from the list.</param>
    /// <param name="change">The new roles, or on or off, or both.</param>
    /// <returns>The account as it is now.</returns>
    internal static async Task<IResult> ChangeAsync(Guid id, StaffChange change, ManageStaffHandler handler, IMapper mapper, CancellationToken ct)
    {
        var result = await handler.ChangeAsync(id, change, ct);
        return result.Status == StaffStatus.Done ? TypedResults.Ok(mapper.Map<StaffResponse>(result.Member)) : Failure(result);
    }

    /// <summary>Super Admin: a new invitation, for a lost password or phone</summary>
    /// <remarks>
    /// Removes the password and the authenticator app, and ends every session of that person. With the new invitation they start as if it were their first day.
    ///
    /// You cannot do it for your own account.
    /// </remarks>
    /// <param name="id">The `id` of the account, from the list.</param>
    /// <returns>The new invitation. An older one does not work any more.</returns>
    internal static async Task<IResult> InviteAgainAsync(Guid id, ManageStaffHandler handler, IMapper mapper, HttpContext http, CancellationToken ct)
    {
        var result = await handler.InviteAgainAsync(id, ct);
        NoStore(http);
        return result.Status == StaffStatus.Done ? TypedResults.Ok(mapper.Map<InviteResponse>(result.Invite)) : Failure(result);
    }

    private static void NoStore(HttpContext http) => http.Response.Headers.CacheControl = "no-store";

    private static IResult Failure(StaffResult result) => result.Status switch
    {
        StaffStatus.Invalid => ApiProblems.Validation(result.Errors!),
        StaffStatus.NotFound => ApiProblems.Problem(NoAccount),
        StaffStatus.EmailTaken => ApiProblems.Problem(ProblemType.EmailTaken),
        StaffStatus.OwnAccount => ApiProblems.Problem(ProblemType.OwnAccount),
        StaffStatus.SwitchedOff => ApiProblems.Problem(SwitchedOff),
        StaffStatus.NotAllowed => ApiProblems.Problem(ProblemType.NotAllowed),
        _ => throw new InvalidOperationException($"No HTTP answer for {result.Status}."),
    };
}
