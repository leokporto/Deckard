namespace Deckard.Core.Sync;

/// <summary>An Entra license as the sync sees it: only the fields the sync owns.</summary>
public sealed record SyncLicense(long Id, string SkuPartNumber, string Name, int? Quantity, bool IsActive);

/// <summary>An open grant with source "entra".</summary>
public sealed record SyncGrant(long Id, long LicenseId, long PersonId, DateOnly StartDate);

public sealed record LicenseCreate(Guid SkuId, string SkuPartNumber, string Name, int Quantity);

/// <summary>New values of the fields the sync owns; manual fields are never part of it.</summary>
public sealed record LicenseUpdate(long LicenseId, string Name, int? Quantity, bool IsActive);

/// <summary>By part number: the license may be created in the same run.</summary>
public sealed record GrantOpen(string SkuPartNumber, long PersonId);

public sealed record GrantClose(long GrantId, DateOnly EndDate);

public sealed record M365SyncPlan(
    IReadOnlyList<LicenseCreate> Creates,
    IReadOnlyList<LicenseUpdate> Updates,
    IReadOnlyList<GrantOpen> Opens,
    IReadOnlyList<GrantClose> Closes,
    int LicensesDeactivated)
{
    public int LicensesCreated => Creates.Count;

    public int LicensesUpdated => Updates.Count - LicensesDeactivated;

    public int GrantsOpened => Opens.Count;

    public int GrantsClosed => Closes.Count;

    public bool IsEmpty => Creates.Count == 0 && Updates.Count == 0 && Opens.Count == 0 && Closes.Count == 0;
}

/// <summary>
/// Pure diff between the Microsoft 365 plans and assignments in Entra ID and the Entra licenses and
/// grants in Deckard (research R8, FR-027 to FR-031). Plans are keyed by part number. Only what differs is
/// planned, so a second run with no Entra changes plans nothing.
/// </summary>
public static class M365SyncPlanner
{
    public static M365SyncPlan Plan(
        IReadOnlyCollection<EntraSku> skus,
        IReadOnlyCollection<EntraUser> users,
        IReadOnlyCollection<SyncLicense> licenses,
        IReadOnlyCollection<SyncGrant> openGrants,
        IReadOnlyDictionary<Guid, long> personIdByObjectId,
        DateOnly today)
    {
        var licenseByPart = licenses.ToDictionary(l => l.SkuPartNumber);
        var partBySkuId = skus.ToDictionary(s => s.SkuId, s => s.SkuPartNumber);
        var skuParts = skus.Select(s => s.SkuPartNumber).ToHashSet();

        var creates = new List<LicenseCreate>();
        var updates = new List<LicenseUpdate>();
        var deactivated = 0;

        foreach (var sku in skus)
        {
            var name = SkuNames.NameFor(sku.SkuPartNumber);
            if (!licenseByPart.TryGetValue(sku.SkuPartNumber, out var license))
            {
                creates.Add(new LicenseCreate(sku.SkuId, sku.SkuPartNumber, name, sku.EnabledUnits));
            }
            else if (license.Name != name || license.Quantity != sku.EnabledUnits || !license.IsActive)
            {
                updates.Add(new LicenseUpdate(license.Id, name, sku.EnabledUnits, IsActive: true));
            }
        }

        // A plan gone from the tenant is kept, deactivated, with its history (its grants end below).
        foreach (var license in licenses.Where(l => l.IsActive && !skuParts.Contains(l.SkuPartNumber)))
        {
            updates.Add(new LicenseUpdate(license.Id, license.Name, license.Quantity, IsActive: false));
            deactivated++;
        }

        // Assignments of accounts that are not people in Deckard, and of plans not subscribed, are ignored.
        var desired = new HashSet<(string Part, long PersonId)>();
        foreach (var user in users)
        {
            if (!personIdByObjectId.TryGetValue(user.ObjectId, out var personId)) continue;
            foreach (var skuId in user.AssignedSkuIds)
            {
                if (partBySkuId.TryGetValue(skuId, out var part)) desired.Add((part, personId));
            }
        }

        var partByLicenseId = licenses.ToDictionary(l => l.Id, l => l.SkuPartNumber);
        var existing = new HashSet<(string Part, long PersonId)>();
        var closes = new List<GrantClose>();
        foreach (var grant in openGrants)
        {
            var key = (partByLicenseId[grant.LicenseId], grant.PersonId);
            existing.Add(key);
            if (!desired.Contains(key))
            {
                closes.Add(new GrantClose(grant.Id, grant.StartDate > today ? grant.StartDate : today));
            }
        }

        // An ended grant is never reopened: a plan given again opens a new grant.
        var opens = desired
            .Where(key => !existing.Contains(key))
            .OrderBy(key => key.Part, StringComparer.Ordinal)
            .ThenBy(key => key.PersonId)
            .Select(key => new GrantOpen(key.Part, key.PersonId))
            .ToList();

        return new M365SyncPlan(creates, updates, opens, closes, deactivated);
    }
}
