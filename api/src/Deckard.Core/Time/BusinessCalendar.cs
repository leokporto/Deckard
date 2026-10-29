namespace Deckard.Core.Time;

/// <summary>
/// Effective dates follow the company calendar (America/Sao_Paulo), not UTC.
/// </summary>
public sealed class BusinessCalendar(TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), SaoPaulo).DateTime);
}
