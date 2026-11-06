using Deckard.Core.Licenses;
using Deckard.Core.Offboarding;

namespace Deckard.Api.Contracts;

public enum TaskItemKind
{
    AssetAssignment,
    LicenseGrant,
    AccessGrant,
    License,
}

/// <param name="IsOpen">Assignment, grant or access still open; for a holder task, the person still holds the license.</param>
/// <param name="LicenseSource">Only for reduce_seat: a manual license has its quantity reduced on completion (FR-022a).</param>
public sealed record TaskItem(TaskItemKind Kind, long Id, string Label, bool IsOpen, LicenseSource? LicenseSource);

public sealed record OffboardingTaskResponse(
    long Id,
    OffboardingTaskKind Kind,
    TaskItem Item,
    DateOnly? DueDate,
    OffboardingTaskStatus Status,
    string? Justification,
    string? ResolvedBy,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset CreatedAt);

public sealed record OffboardingSummary(
    long Id,
    OffboardingStatus Status,
    DateOnly? EffectiveDate,
    string OpenedBy,
    DateTimeOffset OpenedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt,
    string? ReinstatedBy,
    DateTimeOffset? ReinstatedAt,
    int ResolvedCount,
    int TaskCount);

public sealed record OffboardingPerson(long Id, string DisplayName);

/// <param name="CanComplete">Every task resolved and no granted item without a task.</param>
public sealed record OffboardingDetail(
    long Id,
    OffboardingStatus Status,
    DateOnly? EffectiveDate,
    string OpenedBy,
    DateTimeOffset OpenedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt,
    string? ReinstatedBy,
    DateTimeOffset? ReinstatedAt,
    int ResolvedCount,
    int TaskCount,
    OffboardingPerson Person,
    DateTimeOffset ChecklistGeneratedAt,
    IReadOnlyList<OffboardingTaskResponse> Tasks,
    bool CanComplete);

public sealed record ResolveTaskRequest(OffboardingTaskStatus? Status, string? Justification);

/// <param name="EffectiveDate">Default: today.</param>
public sealed record CompleteRequest(DateOnly? EffectiveDate);

public sealed record ItemWithoutTask(OffboardingTaskKind Kind, TaskItem Item);

/// <summary>The "missing" extension of a refused completion (FR-019).</summary>
public sealed record MissingItems(IReadOnlyList<OffboardingTaskResponse> PendingTasks, IReadOnlyList<ItemWithoutTask> ItemsWithoutTask);
