using CertVerify.Application.Ledger;

namespace CertVerify.Application.Tests.Ledger;

/// <summary>The check is due at 02:00 in Dhaka, which is 20:00 UTC the day before.</summary>
public class LedgerCheckScheduleTests
{
    private static DateTimeOffset Utc(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void A_ledger_never_checked_is_due_now()
    {
        Assert.Equal(TimeSpan.Zero, LedgerCheckSchedule.WaitTime(Utc(18, 10), null));
    }

    [Fact]
    public void After_tonights_check_the_next_is_at_two_oclock_tomorrow()
    {
        Assert.Equal(TimeSpan.FromHours(23.5), LedgerCheckSchedule.WaitTime(Utc(17, 20, 30), Utc(17, 20)));
    }

    [Fact]
    public void Just_before_two_oclock_it_still_waits()
    {
        Assert.Equal(TimeSpan.FromMinutes(1), LedgerCheckSchedule.WaitTime(Utc(17, 19, 59), Utc(16, 20)));
    }

    [Fact]
    public void At_two_oclock_it_is_due()
    {
        Assert.Equal(TimeSpan.Zero, LedgerCheckSchedule.WaitTime(Utc(17, 20), Utc(16, 20)));
    }

    [Fact]
    public void A_night_missed_while_the_worker_was_off_is_due_now()
    {
        Assert.Equal(TimeSpan.Zero, LedgerCheckSchedule.WaitTime(Utc(18, 9), Utc(16, 20)));
    }

    [Fact]
    public void Check_now_in_the_evening_does_not_replace_the_nightly_check()
    {
        Assert.Equal(TimeSpan.FromHours(1), LedgerCheckSchedule.WaitTime(Utc(17, 19), Utc(17, 18)));
    }

    /// <summary>A wrong clock, or a made-up row, must not switch the check off.</summary>
    [Fact]
    public void A_last_check_in_the_future_does_not_count()
    {
        Assert.Equal(TimeSpan.Zero, LedgerCheckSchedule.WaitTime(Utc(18, 9), Utc(28, 20)));
    }
}
