namespace Deckard.Infrastructure.Options;

/// <summary>The daily routine (research R1): when it runs, in São Paulo time, and whether the scheduler is on.</summary>
public sealed class RoutineOptions
{
    public const string SectionName = "Deckard:Routine";

    public TimeOnly DailyAt { get; set; } = new(3, 0);

    /// <summary>Off in the integration tests that do not deal with the scheduler.</summary>
    public bool SchedulerEnabled { get; set; } = true;
}
