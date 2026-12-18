using System.Globalization;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CertVerify.Infrastructure.Ledger;

internal sealed class LedgerAlertEmail(CertVerifyDbContext db, IEmailSender email, ILogger<LedgerAlertEmail> logger) : ILedgerAlert
{
    public async Task SendAsync(LedgerCheck check, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(check);
        var superAdmins = await (
            from user in db.Users
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join role in db.Roles on userRole.RoleId equals role.Id
            where role.Name == StaffRoles.SuperAdmin && user.IsActive && user.Email != null
            select user.Email!).ToListAsync(cancellationToken);
        if (superAdmins.Count == 0)
        {
            logger.LogError("The ledger is broken, but there is no active Super Admin to email.");
            return;
        }

        var checkedAt = check.CheckedAt.ToOffset(BoardCalendar.Offset).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
        var body = $"""
            The certificate ledger failed its integrity check.

            First broken entry: #{check.BrokenSequence}
            Problem: {Describe(check.Problem)}
            Checked at: {checkedAt} (Dhaka time)

            Someone may have changed the database directly. Keep the database and its backups as they are,
            and find out who had access before anything is repaired.
            """;
        await email.SendAsync(superAdmins, $"ALERT: certificate ledger broken at entry #{check.BrokenSequence}", body, cancellationToken);
    }

    private static string Describe(LedgerProblem? problem) => problem switch
    {
        LedgerProblem.MissingEntry => "a ledger entry is missing",
        LedgerProblem.BrokenLink => "the entry does not link to the one before it",
        LedgerProblem.ChangedEntry => "the entry was changed",
        LedgerProblem.CertificateMismatch => "the entry does not agree with its certificate",
        LedgerProblem.HistoryRewritten => "the ledger is not the one seen by an earlier check",
        _ => "unknown",
    };
}
