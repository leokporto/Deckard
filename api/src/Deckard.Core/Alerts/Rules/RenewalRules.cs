using Deckard.Core.Licenses;

namespace Deckard.Core.Alerts.Rules;

/// <summary>An active child of a package that inherits the package's validity, with its open grants.</summary>
public sealed record RenewalChild(long LicenseId, string Name, int OpenGrants);

/// <summary>An active license or package with its effective validity (feature 003 FR-009) and next billing.</summary>
public sealed record RenewalCandidate(
    long LicenseId,
    string Name,
    LicenseKind Kind,
    DateOnly? EffectiveEndDate,
    bool EndDateInherited,
    DateOnly? NextBillingDate,
    IReadOnlyList<RenewalChild> Children);

public sealed record LicenseEndPayload(string LicenseName, LicenseKind Kind, int DaysLeft, IReadOnlyList<RenewalChild> Children);

public sealed record LicenseBillingPayload(string LicenseName, LicenseKind Kind, int DaysLeft);

/// <summary>
/// Validity and billing renewals within 60, 30 and 7 days, overdue included (FR-009 to FR-011). A child
/// that inherits its package's validity has no validity alert of its own: the package's lists it.
/// </summary>
public static class RenewalRules
{
    public static IReadOnlyList<DetectedAlert> DetectEnd(IEnumerable<RenewalCandidate> candidates, DateOnly today) =>
        candidates
            .Where(c => !c.EndDateInherited && c.EffectiveEndDate is not null)
            .Select(c => Detect(AlertRule.LicenseEnd, c, c.EffectiveEndDate!.Value, today, days =>
                new LicenseEndPayload(c.Name, c.Kind, days, c.Kind == LicenseKind.Package ? c.Children : [])))
            .OfType<DetectedAlert>()
            .ToList();

    public static IReadOnlyList<DetectedAlert> DetectBilling(IEnumerable<RenewalCandidate> candidates, DateOnly today) =>
        candidates
            .Where(c => c.NextBillingDate is not null)
            .Select(c => Detect(AlertRule.LicenseBilling, c, c.NextBillingDate!.Value, today, days => new LicenseBillingPayload(c.Name, c.Kind, days)))
            .OfType<DetectedAlert>()
            .ToList();

    private static DetectedAlert? Detect(AlertRule rule, RenewalCandidate candidate, DateOnly target, DateOnly today, Func<int, object> payload)
    {
        var daysLeft = target.DayNumber - today.DayNumber;
        if (RenewalBand.For(daysLeft) is not { } band)
        {
            return null;
        }

        return DetectedAlert.Create(
            rule, RenewalBand.Severity(band), AlertEntity.License(candidate.LicenseId), payload(daysLeft),
            band: band, targetDate: target, licenseId: candidate.LicenseId);
    }
}
