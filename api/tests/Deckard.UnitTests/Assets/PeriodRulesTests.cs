using Deckard.Core.Assets;
using Deckard.Core.Time;
using Shouldly;

namespace Deckard.UnitTests.Assets;

public class PeriodRulesTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Today_is_the_Sao_Paulo_date()
    {
        // 02:00 UTC on the 16th is still the 15th in São Paulo (UTC-3).
        var calendar = new BusinessCalendar(new FixedTime(new DateTimeOffset(2026, 3, 16, 2, 0, 0, TimeSpan.Zero)));

        calendar.Today.ShouldBe(new DateOnly(2026, 3, 15));
    }

    [Fact]
    public void Missing_effective_date_is_today() => PeriodRules.Resolve(null, Today).ShouldBe(Today);

    [Fact]
    public void Future_date_is_detected()
    {
        PeriodRules.IsFuture(Today.AddDays(1), Today).ShouldBeTrue();
        PeriodRules.IsFuture(Today, Today).ShouldBeFalse();
    }

    [Fact]
    public void Closing_before_start_is_refused()
    {
        PeriodRules.CheckClose(Today.AddDays(-1), Today).ShouldBe(PeriodRules.CloseBeforeStart);
        PeriodRules.CheckClose(Today, Today).ShouldBeNull();
    }

    [Fact]
    public void Past_period_must_end_before_today_and_not_before_start()
    {
        PeriodRules.CheckPastPeriod(new(2023, 1, 1), Today, Today).ShouldBe(PeriodRules.PastEndNotBeforeToday);
        PeriodRules.CheckPastPeriod(new(2023, 1, 2), new(2023, 1, 1), Today).ShouldBe(PeriodRules.PastEndBeforeStart);
        PeriodRules.CheckPastPeriod(new(2023, 1, 1), new(2023, 12, 31), Today).ShouldBeNull();
    }

    [Fact]
    public void Same_day_end_and_start_do_not_overlap() =>
        PeriodRules.Overlaps(new(2026, 1, 1), new(2026, 2, 1), new(2026, 2, 1), null).ShouldBeFalse();

    [Fact]
    public void Open_period_overlaps_later_period() =>
        PeriodRules.Overlaps(new(2026, 1, 1), null, new(2026, 3, 1), new(2026, 3, 10)).ShouldBeTrue();

    [Fact]
    public void Intersecting_closed_periods_overlap() =>
        PeriodRules.Overlaps(new(2023, 1, 1), new(2023, 12, 31), new(2023, 6, 1), new(2024, 1, 1)).ShouldBeTrue();

    [Fact]
    public void Empty_period_never_overlaps() =>
        PeriodRules.Overlaps(new(2026, 1, 10), new(2026, 1, 10), new(2026, 1, 1), null).ShouldBeFalse();
}
