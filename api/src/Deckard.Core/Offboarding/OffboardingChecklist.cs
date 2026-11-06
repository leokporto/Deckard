using Deckard.Core.Licenses;

namespace Deckard.Core.Offboarding;

public sealed record OpenAssignment(long Id, DateOnly Start, string Label);

/// <summary>An open license grant made to the person (grants to assets follow the asset and never appear).</summary>
public sealed record OpenPersonGrant(
    long Id, DateOnly Start, string Label, long LicenseId, LicenseBilling? Billing, DateOnly? NextBillingDate, LicenseSource Source);

public sealed record OpenAccess(long Id, DateOnly Start, string Label);

/// <summary>An active license whose holder is the person.</summary>
public sealed record HeldLicense(long Id, string Label);

/// <summary>Everything granted to the person right now (research R4).</summary>
public sealed record OpenItems(
    IReadOnlyList<OpenAssignment> Assignments,
    IReadOnlyList<OpenPersonGrant> Grants,
    IReadOnlyList<OpenAccess> Accesses,
    IReadOnlyList<HeldLicense> HeldLicenses)
{
    public static readonly OpenItems Empty = new([], [], [], []);
}

/// <summary>
/// A task identified by its kind and the id of the item it references: the asset assignment, license
/// grant, access grant or license, depending on the kind.
/// </summary>
public sealed record ExistingTask(OffboardingTaskKind Kind, long ItemId);

public sealed record PlannedTask(OffboardingTaskKind Kind, long ItemId, DateOnly? DueDate, string Label);

/// <summary>
/// The single definition of "what needs a task" (research R4), shared by opening the offboarding,
/// "Atualizar checklist" and the completion check. It only adds: existing tasks are never changed or
/// dropped, even when their item is already closed (FR-017, FR-023, FR-029).
/// </summary>
public static class OffboardingChecklist
{
    public static IReadOnlyList<PlannedTask> Expected(OpenItems items)
    {
        var tasks = new List<PlannedTask>();
        tasks.AddRange(items.Assignments.Select(a => new PlannedTask(OffboardingTaskKind.CollectAsset, a.Id, null, a.Label)));

        foreach (var grant in items.Grants)
        {
            tasks.Add(new PlannedTask(OffboardingTaskKind.RemoveLicense, grant.Id, null, grant.Label));
            if (grant.Billing == LicenseBilling.PerSeat)
            {
                tasks.Add(new PlannedTask(OffboardingTaskKind.ReduceSeat, grant.Id, grant.NextBillingDate, grant.Label));
            }
        }

        tasks.AddRange(items.Accesses.Select(a => new PlannedTask(OffboardingTaskKind.RevokeAccess, a.Id, null, a.Label)));
        tasks.AddRange(items.HeldLicenses.Select(l => new PlannedTask(OffboardingTaskKind.TransferHolder, l.Id, null, l.Label)));
        return tasks;
    }

    public static IReadOnlyList<PlannedTask> MissingTasks(OpenItems items, IReadOnlyCollection<ExistingTask> existing)
    {
        var known = existing.ToHashSet();
        return Expected(items).Where(t => !known.Contains(new ExistingTask(t.Kind, t.ItemId))).ToList();
    }
}
