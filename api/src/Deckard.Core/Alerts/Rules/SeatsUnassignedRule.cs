using Deckard.Core.Licenses;

namespace Deckard.Core.Alerts.Rules;

/// <summary>An active license with its paid seats without owner (feature 003 FR-023).</summary>
public sealed record SeatCandidate(
    long LicenseId, string Name, LicenseBilling? Billing, int UnassignedPaidSeats, DateOnly? NextBillingDate, string? PortalUrl);

public sealed record SeatsUnassignedPayload(string LicenseName, int UnassignedSeats, DateOnly NextBillingDate, string? PortalUrl);

/// <summary>FR-012: paid seats without owner on a per-seat license billed within 30 days, overdue included.</summary>
public static class SeatsUnassignedRule
{
    public const int DaysAhead = 30;

    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<SeatCandidate> candidates, DateOnly today) =>
        candidates
            .Where(c => c.Billing == LicenseBilling.PerSeat
                && c.UnassignedPaidSeats > 0
                && c.NextBillingDate is { } date
                && date.DayNumber - today.DayNumber <= DaysAhead)
            .Select(c => DetectedAlert.Create(
                AlertRule.SeatsUnassigned, AlertSeverity.Warning, AlertEntity.License(c.LicenseId),
                new SeatsUnassignedPayload(c.Name, c.UnassignedPaidSeats, c.NextBillingDate!.Value, c.PortalUrl),
                licenseId: c.LicenseId))
            .ToList();
}
