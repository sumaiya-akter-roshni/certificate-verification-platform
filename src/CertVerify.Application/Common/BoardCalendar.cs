namespace CertVerify.Application.Common;

/// <summary>Dates as the Board sees them: Bangladesh time (UTC+6), for the issue date and the number's year.</summary>
public static class BoardCalendar
{
    // Bangladesh has had no daylight saving since 2009, so a fixed offset is exact and needs no time zone data on the server.
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(Offset).DateTime);

    /// <summary>The moment this day begins in Bangladesh.</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new(DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified), Offset);
}
