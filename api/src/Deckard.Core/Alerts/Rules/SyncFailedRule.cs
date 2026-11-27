namespace Deckard.Core.Alerts.Rules;

/// <summary>The most recent Entra sync run, by start time.</summary>
public sealed record LastSyncRun(long Id, DateTimeOffset StartedAt, bool Failed, string? ErrorMessage);

public sealed record SyncFailedPayload(long SyncRunId, DateTimeOffset StartedAt, string? ErrorMessage);

/// <summary>
/// FR-017: while the most recent sync failed, one warning about the system. The key never changes, so
/// consecutive failures keep the same alert with the latest error.
/// </summary>
public static class SyncFailedRule
{
    public static IReadOnlyList<DetectedAlert> Detect(LastSyncRun? last) =>
        last is { Failed: true }
            ? [DetectedAlert.Create(AlertRule.SyncFailed, AlertSeverity.Warning, AlertEntity.System,
                new SyncFailedPayload(last.Id, last.StartedAt, last.ErrorMessage))]
            : [];
}
