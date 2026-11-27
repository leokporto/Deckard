namespace Deckard.Core.Alerts.Rules;

public sealed record OverAllocatedCandidate(long LicenseId, string Name, int Quantity, int Consumed);

public sealed record OverAllocatedPayload(string LicenseName, int Quantity, int Consumed, int Excess);

/// <summary>FR-013: an active, non-shared license granted beyond its quantity (feature 003 FR-022).</summary>
public static class OverAllocatedRule
{
    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<OverAllocatedCandidate> candidates) =>
        candidates
            .Where(c => c.Consumed > c.Quantity)
            .Select(c => DetectedAlert.Create(
                AlertRule.OverAllocated, AlertSeverity.Warning, AlertEntity.License(c.LicenseId),
                new OverAllocatedPayload(c.Name, c.Quantity, c.Consumed, c.Consumed - c.Quantity),
                licenseId: c.LicenseId))
            .ToList();
}
