namespace Deckard.Core.Alerts;

/// <summary>When the daily routine runs next (research R1). There is no catch-up: the next time is always after now.</summary>
public static class RoutineSchedule
{
    public static DateTimeOffset NextOccurrence(DateTimeOffset nowUtc, TimeOnly dailyAt, TimeZoneInfo zone)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(nowUtc, zone).DateTime);
        for (var day = 0; ; day++)
        {
            var candidate = ToUtc(today.AddDays(day), dailyAt, zone);
            if (candidate > nowUtc)
            {
                return candidate;
            }
        }
    }

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            // Skipped by a daylight saving change: run when the clock reaches the same minute an hour later.
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
