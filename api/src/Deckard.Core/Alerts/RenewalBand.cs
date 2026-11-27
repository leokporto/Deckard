namespace Deckard.Core.Alerts;

/// <summary>Renewal bands of 60, 30 and 7 days (FR-009, research R6). Overdue dates stay in the 7-day band.</summary>
public static class RenewalBand
{
    public const int Widest = 60;

    public static int? For(int daysLeft) => daysLeft switch
    {
        <= 7 => 7,
        <= 30 => 30,
        <= 60 => 60,
        _ => null,
    };

    public static AlertSeverity Severity(int band) => band switch
    {
        60 => AlertSeverity.Info,
        30 => AlertSeverity.Warning,
        7 => AlertSeverity.Critical,
        _ => throw new ArgumentOutOfRangeException(nameof(band), band, "Unknown renewal band."),
    };
}
