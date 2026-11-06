using Deckard.Core.Assets;
using Deckard.Core.People;

namespace Deckard.Api.Contracts;

public sealed record PersonListItem(
    long Id,
    PersonSource Source,
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    bool? AccountEnabled,
    bool IsActive,
    int OpenAssetCount,
    DateOnly? OffboardedOn,
    bool HasOpenOffboarding);

public sealed record PersonDetail(
    long Id,
    PersonSource Source,
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    bool? AccountEnabled,
    bool IsActive,
    int OpenAssetCount,
    string? Phone,
    string? Notes,
    Guid? EntraObjectId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateOnly? OffboardedOn,
    bool HasOpenOffboarding,
    long? OpenOffboardingId);

public sealed record PreviousHolder(long PersonId, string DisplayName, DateOnly StartDate, DateOnly EndDate);

public sealed record PersonCurrentAsset(
    long AssignmentId,
    long AssetId,
    string AssetTag,
    AssetType AssetType,
    string? Model,
    AssetStatus Status,
    DateOnly StartDate,
    IReadOnlyList<PreviousHolder> PreviousHolders);

public sealed record PersonPastAsset(
    long AssignmentId,
    long AssetId,
    string AssetTag,
    AssetType AssetType,
    string? Model,
    DateOnly StartDate,
    DateOnly EndDate,
    AssignmentEndReason EndReason);

public sealed record PersonAssetsResponse(IReadOnlyList<PersonCurrentAsset> Current, IReadOnlyList<PersonPastAsset> Past);

public sealed record CreatePersonRequest(
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    string? Phone,
    string? Notes);

public sealed record UpdatePersonRequest(
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    string? Phone,
    string? Notes);
