namespace Deckard.Core.Alerts;

/// <summary>An alert a rule found in the current data. <see cref="Payload"/> is serialized as the alert's JSON (research R7).</summary>
public sealed record DetectedAlert(
    AlertRule Rule,
    AlertSeverity Severity,
    AlertEntity Entity,
    string Key,
    int? Band,
    DateOnly? TargetDate,
    long? LicenseId,
    long? PersonId,
    long? AssetId,
    object Payload)
{
    public static DetectedAlert Create(
        AlertRule rule,
        AlertSeverity severity,
        AlertEntity entity,
        object payload,
        int? band = null,
        DateOnly? targetDate = null,
        long? licenseId = null,
        long? personId = null,
        long? assetId = null) =>
        new(rule, severity, entity, AlertKey.For(rule, entity, band, targetDate), band, targetDate, licenseId, personId, assetId, payload);
}

/// <summary>An alert still open in the database, as the reconciliation needs it.</summary>
public sealed record OpenAlert(long Id, string Key, AlertRule Rule, int? Band, DateOnly? TargetDate);
