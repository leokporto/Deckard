namespace Deckard.Core.Alerts;

public sealed record AlertRefresh(long AlertId, DetectedAlert Alert);

public sealed record AlertClose(long AlertId, AlertCloseReason Reason);

public sealed record ReconciliationPlan(
    IReadOnlyList<DetectedAlert> Inserts,
    IReadOnlyList<AlertRefresh> Refreshes,
    IReadOnlyList<AlertClose> Closes);

/// <summary>
/// Compares the open alerts of one rule with what the rule detects now (research R5): new keys are
/// inserted, known keys refreshed (read marks untouched), and missing keys closed. A missing renewal
/// alert whose entity and target date reappear in another band closes as band_changed.
/// </summary>
public static class AlertReconciliation
{
    public static ReconciliationPlan Plan(IReadOnlyList<OpenAlert> open, IReadOnlyList<DetectedAlert> detected)
    {
        var detectedByKey = new Dictionary<string, DetectedAlert>(StringComparer.Ordinal);
        foreach (var alert in detected)
        {
            if (!detectedByKey.TryAdd(alert.Key, alert))
            {
                throw new InvalidOperationException($"Rule {alert.Rule} detected the key \"{alert.Key}\" twice.");
            }
        }

        var openByKey = open.ToDictionary(a => a.Key, StringComparer.Ordinal);
        var inserts = new List<DetectedAlert>();
        var refreshes = new List<AlertRefresh>();
        foreach (var alert in detected)
        {
            if (openByKey.TryGetValue(alert.Key, out var existing))
            {
                refreshes.Add(new AlertRefresh(existing.Id, alert));
            }
            else
            {
                inserts.Add(alert);
            }
        }

        var closes = open
            .Where(a => !detectedByKey.ContainsKey(a.Key))
            .Select(a => new AlertClose(a.Id, MovedBand(a, detected) ? AlertCloseReason.BandChanged : AlertCloseReason.Resolved))
            .ToList();

        return new ReconciliationPlan(inserts, refreshes, closes);
    }

    private static bool MovedBand(OpenAlert open, IReadOnlyList<DetectedAlert> detected) =>
        open.TargetDate is not null
        && detected.Any(d =>
            d.Rule == open.Rule
            && d.TargetDate == open.TargetDate
            && d.Band != open.Band
            && AlertKey.EntityOf(d.Key) == AlertKey.EntityOf(open.Key));
}
