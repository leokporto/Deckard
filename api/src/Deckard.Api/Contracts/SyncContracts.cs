using Deckard.Core.Sync;

namespace Deckard.Api.Contracts;

public sealed record SyncRunResponse(
    long Id,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    string TriggeredBy,
    SyncStatus Status,
    int CreatedCount,
    int UpdatedCount,
    int DisabledCount,
    int LicensesCreated,
    int LicensesUpdated,
    int LicensesDeactivated,
    int GrantsOpened,
    int GrantsClosed,
    string? ErrorMessage);

public sealed record LastSyncResponse(SyncRunResponse? Run);
