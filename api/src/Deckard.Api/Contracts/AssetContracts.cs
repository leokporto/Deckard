using Deckard.Core.Assets;

namespace Deckard.Api.Contracts;

public sealed record CurrentHolder(long PersonId, string DisplayName, DateOnly StartDate);

public sealed record AssetRef(long AssetId, string AssetTag);

public sealed record AssetListItem(
    long Id,
    string AssetTag,
    AssetType Type,
    AssetStatus Status,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    CurrentHolder? CurrentHolder);

public sealed record AssetDetail(
    long Id,
    string AssetTag,
    AssetType Type,
    AssetStatus Status,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    CurrentHolder? CurrentHolder,
    DateOnly? PurchaseDate,
    DateOnly? WarrantyEnd,
    ServerEnvironment? Environment,
    int? CpuCores,
    AssetRef? Host,
    IReadOnlyList<AssetRef> HostedVms,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// Enum fields are nullable so a missing value is reported instead of defaulting to the first member.
public sealed record CreateAssetRequest(
    string AssetTag,
    AssetType? Type,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    DateOnly? PurchaseDate,
    DateOnly? WarrantyEnd,
    ServerEnvironment? Environment,
    int? CpuCores,
    long? HostAssetId,
    string? Notes);

public sealed record UpdateAssetRequest(
    string AssetTag,
    string? SerialNumber,
    string? Manufacturer,
    string? Model,
    DateOnly? PurchaseDate,
    DateOnly? WarrantyEnd,
    ServerEnvironment? Environment,
    int? CpuCores,
    long? HostAssetId,
    string? Notes);

public sealed record TimelineAssignment(
    long Id,
    long PersonId,
    string DisplayName,
    DateOnly StartDate,
    DateOnly? EndDate,
    AssignmentEndReason? EndReason,
    string? Note,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt);

public sealed record TimelineStatusChange(
    long Id,
    AssetStatus? FromStatus,
    AssetStatus ToStatus,
    DateOnly EffectiveDate,
    string? Note,
    string CreatedBy,
    DateTimeOffset CreatedAt);

/// <summary>Assignments and status changes; the SPA interleaves them (research R11).</summary>
public sealed record AssetTimelineResponse(IReadOnlyList<TimelineAssignment> Assignments, IReadOnlyList<TimelineStatusChange> StatusChanges);

public sealed record AssignRequest(long PersonId, DateOnly? EffectiveDate, string? Note);

public sealed record TransferRequest(long PersonId, DateOnly? EffectiveDate, string? Note);

public sealed record ReturnRequest(AssetStatus? TargetStatus, DateOnly? EffectiveDate, string? Note);

public sealed record ChangeStatusRequest(AssetStatus? Status, DateOnly? EffectiveDate, string? Note);

public sealed record CorrectionRequest(string Note);

public sealed record PastAssignmentRequest(long PersonId, DateOnly? StartDate, DateOnly? EndDate, string? Note);
