using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using FluentValidation;

namespace CertVerify.Application.Users;

/// <summary>
/// US-01: a Super Admin invites staff, changes roles and switches accounts off. Nobody changes their own account,
/// so the person who acts stays a Super Admin and there is always at least one.
/// </summary>
public sealed class ManageStaffHandler(
    IStaffAccounts accounts,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<StaffFields> fieldsValidator,
    IValidator<StaffChange> changeValidator)
{
    public async Task<StaffResult> InviteAsync(StaffFields fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (fieldsValidator.Validate(fields) is { IsValid: false } errors)
        {
            return new(StaffStatus.Invalid, Errors: errors);
        }

        var email = fields.Email!.Trim();
        var roles = Ordered(fields.Roles!);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var invite = await accounts.CreateAsync(fields.FullName!.Trim(), email, roles, cancellationToken);
        if (invite is null)
        {
            return new(StaffStatus.EmailTaken);
        }

        await WriteAsync(AuditActions.Create, invite.Id, new { email, roles = Text(roles) }, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(StaffStatus.Done, Invite: invite);
    }

    public async Task<StaffResult> ChangeAsync(Guid id, StaffChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (changeValidator.Validate(change) is { IsValid: false } errors)
        {
            return new(StaffStatus.Invalid, Errors: errors);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var (member, refused) = await FindAsync(id, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        var changes = new Dictionary<string, object>();
        var roles = Ordered(change.Roles ?? member!.Roles);
        if (!roles.SequenceEqual(member!.Roles))
        {
            await accounts.SetRolesAsync(id, roles, cancellationToken);
            changes["roles"] = new { from = Text(member.Roles), to = Text(roles) };
        }
        var wasActive = member.State != StaffState.Off;
        if (change.IsActive is { } isActive && isActive != wasActive)
        {
            await accounts.SetActiveAsync(id, isActive, cancellationToken);
            changes["isActive"] = new { from = wasActive, to = isActive };
        }

        if (changes.Count > 0)
        {
            await WriteAsync(AuditActions.Update, id, new { email = member.Email, changes }, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        return new(StaffStatus.Done, await accounts.FindAsync(id, cancellationToken));
    }

    public async Task<StaffResult> InviteAgainAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var (member, refused) = await FindAsync(id, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }
        if (member!.State == StaffState.Off)
        {
            return new(StaffStatus.SwitchedOff);
        }

        var invite = await accounts.InviteAgainAsync(id, cancellationToken);
        await WriteAsync(AuditActions.Update, id, new { email = member.Email, invitedAgain = true }, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(StaffStatus.Done, Invite: invite);
    }

    private async Task<(StaffMember? Member, StaffResult? Refused)> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var actor = currentUser.UserId ?? throw new InvalidOperationException("Changing an account needs a logged-in user.");
        if (id == actor)
        {
            return (null, new(StaffStatus.OwnAccount));
        }

        // Two Super Admins may switch each other off at the same moment. The second one waits here, and is out.
        if (!await accounts.LockSuperAdminAsync(actor, cancellationToken))
        {
            return (null, new(StaffStatus.NotAllowed));
        }
        return await accounts.FindAsync(id, cancellationToken) is { } member ? (member, null) : (null, new(StaffStatus.NotFound));
    }

    private Task WriteAsync(string action, Guid id, object details, CancellationToken cancellationToken) =>
        audit.WriteAsync(new AuditEntry(action, AuditEntities.User, id.ToString(), details), cancellationToken);

    private static List<string> Ordered(IEnumerable<string> roles) => roles.Distinct().Order(StringComparer.Ordinal).ToList();

    private static string Text(IEnumerable<string> roles) => string.Join(", ", roles);
}
