namespace Deckard.Core.Alerts.Rules;

public enum GrantTargetKind
{
    Person,
    Asset,
}

/// <summary>Who holds an open grant of the license: a person or an asset.</summary>
public sealed record GrantTarget(GrantTargetKind Kind, long Id, string Name);

/// <summary>An active license with a holder (feature 003 FR-007) and the targets of its open grants.</summary>
public sealed record HolderCandidate(
    long LicenseId,
    string LicenseName,
    long HolderId,
    string HolderName,
    bool HolderDisabled,
    bool HolderOffboarded,
    IReadOnlyList<GrantTarget> Targets);

public sealed record HolderInactivePayload(
    string LicenseName, string HolderName, bool HolderDisabled, bool HolderOffboarded, IReadOnlyList<GrantTarget> Targets);

/// <summary>
/// FR-014: the holder is disabled in Entra ID or offboarded in Deckard. One alert per license; a new
/// inactive holder keeps the alert and moves its person reference (research R5).
/// </summary>
public static class HolderInactiveRule
{
    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<HolderCandidate> candidates) =>
        candidates
            .Where(c => c.HolderDisabled || c.HolderOffboarded)
            .Select(c => DetectedAlert.Create(
                AlertRule.HolderInactive, AlertSeverity.Warning, AlertEntity.License(c.LicenseId),
                new HolderInactivePayload(c.LicenseName, c.HolderName, c.HolderDisabled, c.HolderOffboarded, c.Targets),
                licenseId: c.LicenseId, personId: c.HolderId))
            .ToList();
}
