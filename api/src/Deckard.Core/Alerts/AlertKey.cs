using System.Globalization;
using System.Text.Json;

namespace Deckard.Core.Alerts;

/// <summary>
/// Deduplication key rule:entity:band (research R4). Renewal alerts carry the target date in the band
/// segment ("30@2027-01-31"), so a new date in the same band is a new alert (FR-019).
/// </summary>
public static class AlertKey
{
    public static string For(AlertRule rule, AlertEntity entity, int? band = null, DateOnly? targetDate = null)
    {
        var bandPart = band switch
        {
            null => "-",
            { } b when targetDate is { } date => $"{b}@{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
            { } b => b.ToString(CultureInfo.InvariantCulture),
        };
        return $"{RuleText(rule)}:{entity}:{bandPart}";
    }

    /// <summary>The entity segment of a key, e.g. "license/42".</summary>
    public static string EntityOf(string key) => key.Split(':')[1];

    // Same snake_case the schema CHECK uses for the rule column.
    private static string RuleText(AlertRule rule) => JsonNamingPolicy.SnakeCaseLower.ConvertName(rule.ToString());
}
