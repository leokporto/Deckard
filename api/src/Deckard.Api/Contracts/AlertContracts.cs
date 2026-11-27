using System.Text.Json;
using Deckard.Core.Alerts;

namespace Deckard.Api.Contracts;

/// <summary>An alert as the SPA shows it (contract "Avisos"). <see cref="Read"/> is the caller's own mark.</summary>
public sealed record AlertItem(
    long Id,
    AlertRule Rule,
    AlertSeverity Severity,
    int? Band,
    DateOnly? TargetDate,
    long? LicenseId,
    long? PersonId,
    long? AssetId,
    JsonElement Payload,
    DateTimeOffset OpenedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset? ClosedAt,
    AlertCloseReason? CloseReason,
    bool Read);

public sealed record UnreadCount(int Count);

public sealed record ReadAllResult(int Marked);

/// <summary>Query string of GET /api/alerts; every filter is optional.</summary>
public sealed class AlertQuery
{
    public string? Status { get; init; }
    public string? Severity { get; init; }
    public string? Rule { get; init; }
    public bool? Read { get; init; }
    public long? LicenseId { get; init; }
    public long? PersonId { get; init; }
    public long? AssetId { get; init; }
}
