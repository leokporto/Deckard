using Deckard.Core.Alerts;
using Shouldly;

namespace Deckard.UnitTests.Alerts;

public class RoutineScheduleTests
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly TimeOnly ThreeAm = new(3, 0);

    // São Paulo is UTC-3 (no daylight saving since 2019).
    private static DateTimeOffset Brt(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3)).ToUniversalTime();

    [Fact]
    public void Before_three_runs_today() =>
        RoutineSchedule.NextOccurrence(Brt(2026, 3, 15, 2, 59), ThreeAm, SaoPaulo)
            .ShouldBe(new DateTimeOffset(2026, 3, 15, 6, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Exactly_at_three_runs_tomorrow() =>
        RoutineSchedule.NextOccurrence(Brt(2026, 3, 15, 3, 0), ThreeAm, SaoPaulo).ShouldBe(Brt(2026, 3, 16, 3, 0));

    [Fact]
    public void After_three_runs_tomorrow() =>
        RoutineSchedule.NextOccurrence(Brt(2026, 3, 15, 10, 0), ThreeAm, SaoPaulo).ShouldBe(Brt(2026, 3, 16, 3, 0));

    [Fact]
    public void Turns_the_year() =>
        RoutineSchedule.NextOccurrence(Brt(2026, 12, 31, 23, 59), ThreeAm, SaoPaulo).ShouldBe(Brt(2027, 1, 1, 3, 0));

    [Fact]
    public void Honors_another_configured_time() =>
        RoutineSchedule.NextOccurrence(Brt(2026, 3, 15, 10, 0), new TimeOnly(22, 30), SaoPaulo).ShouldBe(Brt(2026, 3, 15, 22, 30));

    [Fact]
    public void A_time_that_does_not_exist_in_the_zone_moves_one_hour_later()
    {
        // In 2018 São Paulo skipped from 00:00 to 01:00 on 4 November.
        var next = RoutineSchedule.NextOccurrence(Brt(2018, 11, 3, 12, 0), new TimeOnly(0, 30), SaoPaulo);

        next.ShouldBe(new DateTimeOffset(2018, 11, 4, 1, 30, 0, TimeSpan.FromHours(-2)).ToUniversalTime());
    }
}
