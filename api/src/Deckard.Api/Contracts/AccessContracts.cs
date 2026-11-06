using Deckard.Core.Access;

namespace Deckard.Api.Contracts;

public sealed record AccessSystemListItem(long Id, string Name, string? Description, bool IsActive, int OpenGrantCount);

public sealed record AccessSystemDetail(
    long Id,
    string Name,
    string? Description,
    bool IsActive,
    int OpenGrantCount,
    string? Notes,
    IReadOnlyList<AccessGrantResponse> OpenGrants,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SystemRequest(string Name, string? Description, string? Notes);

public sealed record AccessSystemRef(long Id, string Name);

public sealed record AccessPersonRef(long Id, string DisplayName);

/// <summary>The <c>AccessGrant</c> of the HTTP contract. A correction has EndReason = correction and an empty period.</summary>
public sealed record AccessGrantResponse(
    long Id,
    AccessSystemRef System,
    AccessPersonRef Person,
    string Account,
    DateOnly StartDate,
    DateOnly? EndDate,
    AccessEndReason? EndReason,
    string? Note,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt);

/// <param name="StartDate">Default: today.</param>
public sealed record AccessGrantRequest(long SystemId, long PersonId, string Account, DateOnly? StartDate, string? Note);

/// <summary>The reason is always "revocation".</summary>
public sealed record RevokeAccessRequest(DateOnly? EndDate, string? Note);

public sealed record AccessCorrectionRequest(string Note);
