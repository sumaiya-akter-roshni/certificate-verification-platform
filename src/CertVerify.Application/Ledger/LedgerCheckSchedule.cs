using CertVerify.Application.Common;

namespace CertVerify.Application.Ledger;

/// <summary>The daily check runs at 02:00 Bangladesh time (docs/03_System_Architecture.md 6.5).</summary>
public static class LedgerCheckSchedule
{
    public static readonly TimeOnly RunAt = new(2, 0);

    /// <summary>
    /// How long to wait before the next check. Zero when the last 02:00 was missed, for example
    /// because the API was off during the night. A check from the future does not count.
    /// </summary>
    public static TimeSpan WaitTime(DateTimeOffset now, DateTimeOffset? lastCheck)
    {
        var local = now.ToOffset(BoardCalendar.Offset);
        var today = new DateTimeOffset(local.Date.Add(RunAt.ToTimeSpan()), BoardCalendar.Offset);
        var lastDue = local >= today ? today : today.AddDays(-1);
        return lastCheck is null || lastCheck < lastDue || lastCheck > now ? TimeSpan.Zero : lastDue.AddDays(1) - now;
    }
}
