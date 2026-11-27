using Deckard.Core.Assets;

namespace Deckard.Core.Alerts.Rules;

/// <summary>An open grant of an active license to an asset, with the license restriction and the asset's environment.</summary>
public sealed record DevTestGrant(
    long GrantId, long LicenseId, string LicenseName, bool DevTestOnly, long AssetId, string AssetTag, ServerEnvironment? Environment);

public sealed record DevTestInProductionPayload(string LicenseName, long GrantId, long AssetId, string AssetTag);

/// <summary>
/// FR-015: a license restricted to development and test granted to a production server. Only direct
/// grants count; coverage by a host is not a grant (feature 003 FR-037).
/// </summary>
public static class DevTestInProductionRule
{
    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<DevTestGrant> grants) =>
        grants
            .Where(g => g.DevTestOnly && g.Environment == ServerEnvironment.Production)
            .Select(g => DetectedAlert.Create(
                AlertRule.DevTestInProduction, AlertSeverity.Critical, AlertEntity.LicenseGrant(g.GrantId),
                new DevTestInProductionPayload(g.LicenseName, g.GrantId, g.AssetId, g.AssetTag),
                licenseId: g.LicenseId, assetId: g.AssetId))
            .ToList();
}
