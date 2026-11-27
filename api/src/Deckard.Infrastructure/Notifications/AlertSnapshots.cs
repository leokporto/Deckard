using Dapper;
using Deckard.Core.Alerts.Rules;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.Infrastructure.Data;

namespace Deckard.Infrastructure.Notifications;

/// <summary>
/// Reads the slice of data each risk rule needs (research R5). Read-only queries; nothing here writes.
/// </summary>
public static class AlertSnapshots
{
    private const string LastSyncRunSql = """
        SELECT TOP (1) id AS Id, started_at AS StartedAt, CAST(CASE WHEN status = 'failed' THEN 1 ELSE 0 END AS bit) AS Failed,
               error_message AS ErrorMessage
        FROM sync_run
        ORDER BY started_at DESC, id DESC
        """;

    // Only active licenses and packages (FR-008); validity and seats come from v_license_usage (feature 003).
    private const string RenewalCandidatesSql = """
        SELECT l.id, l.name, l.kind AS kind_text, u.effective_end_date, u.end_date_inherited, l.next_billing_date
        FROM license l
        JOIN v_license_usage u ON u.license_id = l.id
        WHERE l.is_active = 1
        """;

    // Active children without a validity of their own inherit the package's (feature 003 FR-009).
    private const string InheritingChildrenSql = """
        SELECT c.parent_id, c.id AS license_id, c.name,
               (SELECT COUNT(*) FROM license_grant g WHERE g.license_id = c.id AND g.end_date IS NULL) AS open_grants
        FROM license c
        WHERE c.parent_id IS NOT NULL AND c.is_active = 1 AND c.end_date IS NULL
        ORDER BY c.name, c.id
        """;

    private const string SeatCandidatesSql = """
        SELECT l.id, l.name, l.billing AS billing_text, u.unassigned_paid_seats, l.next_billing_date, l.portal_url
        FROM license l
        JOIN v_license_usage u ON u.license_id = l.id
        WHERE l.is_active = 1 AND u.unassigned_paid_seats > 0
        """;

    private sealed class RenewalRow
    {
        public long Id { get; init; }
        public string Name { get; init; } = "";
        public string KindText { get; init; } = "";
        public DateOnly? EffectiveEndDate { get; init; }
        public bool EndDateInherited { get; init; }
        public DateOnly? NextBillingDate { get; init; }
    }

    private sealed class ChildRow
    {
        public long ParentId { get; init; }
        public long LicenseId { get; init; }
        public string Name { get; init; } = "";
        public int OpenGrants { get; init; }
    }

    private sealed class SeatRow
    {
        public long Id { get; init; }
        public string Name { get; init; } = "";
        public string? BillingText { get; init; }
        public int UnassignedPaidSeats { get; init; }
        public DateOnly? NextBillingDate { get; init; }
        public string? PortalUrl { get; init; }
    }

    public static Task<IReadOnlyList<RenewalCandidate>> RenewalCandidatesAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<RenewalCandidate>>(async (connection, token) =>
        {
            var licenses = await connection.QueryAsync<RenewalRow>(new CommandDefinition(RenewalCandidatesSql, cancellationToken: token));
            var children = (await connection.QueryAsync<ChildRow>(new CommandDefinition(InheritingChildrenSql, cancellationToken: token)))
                .ToLookup(c => c.ParentId);
            return licenses
                .Select(l => new RenewalCandidate(
                    l.Id, l.Name, EnumText.Parse<LicenseKind>(l.KindText), l.EffectiveEndDate, l.EndDateInherited, l.NextBillingDate,
                    children[l.Id].Select(c => new RenewalChild(c.LicenseId, c.Name, c.OpenGrants)).ToList()))
                .ToList();
        }, cancellationToken);

    public static Task<IReadOnlyList<SeatCandidate>> SeatCandidatesAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<SeatCandidate>>(async (connection, token) =>
            (await connection.QueryAsync<SeatRow>(new CommandDefinition(SeatCandidatesSql, cancellationToken: token)))
                .Select(s => new SeatCandidate(
                    s.Id, s.Name, EnumText.ParseOrNull<LicenseBilling>(s.BillingText), s.UnassignedPaidSeats, s.NextBillingDate, s.PortalUrl))
                .ToList(),
            cancellationToken);

    // The view only flags non-shared licenses with a quantity (feature 003 FR-021, FR-022).
    private const string OverAllocatedSql = """
        SELECT l.id AS LicenseId, l.name AS Name, l.quantity AS Quantity, u.consumed AS Consumed
        FROM license l
        JOIN v_license_usage u ON u.license_id = l.id
        WHERE l.is_active = 1 AND u.over_allocated = 1
        """;

    // Offboarded = a completed offboarding not reinstated (feature 004, research R2).
    private const string HoldersSql = """
        SELECT l.id AS license_id, l.name AS license_name, p.id AS holder_id, p.display_name AS holder_name,
               CAST(CASE WHEN p.account_enabled = 0 THEN 1 ELSE 0 END AS bit) AS holder_disabled,
               CAST(CASE WHEN done.id IS NULL THEN 0 ELSE 1 END AS bit) AS holder_offboarded
        FROM license l
        JOIN person p ON p.id = l.holder_person_id
        OUTER APPLY (SELECT o.id FROM offboarding o
                     WHERE o.person_id = p.id AND o.status = 'completed' AND o.reinstated_at IS NULL) done
        WHERE l.is_active = 1 AND (p.account_enabled = 0 OR done.id IS NOT NULL)
        """;

    private const string HolderTargetsSql = """
        SELECT g.license_id, CASE WHEN g.person_id IS NOT NULL THEN 'person' ELSE 'asset' END AS kind_text,
               COALESCE(g.person_id, g.asset_id) AS id, COALESCE(p.display_name, a.asset_tag) AS name
        FROM license_grant g
        JOIN license l ON l.id = g.license_id
        LEFT JOIN person p ON p.id = g.person_id
        LEFT JOIN asset a ON a.id = g.asset_id
        WHERE g.end_date IS NULL AND l.holder_person_id IS NOT NULL AND l.is_active = 1
        ORDER BY name, id
        """;

    // Only direct grants to an asset; coverage by a host is not a grant (feature 003 FR-037).
    private const string DevTestGrantsSql = """
        SELECT g.id AS grant_id, l.id AS license_id, l.name AS license_name, l.dev_test_only, a.id AS asset_id, a.asset_tag,
               a.environment AS environment_text
        FROM license_grant g
        JOIN license l ON l.id = g.license_id
        JOIN asset a ON a.id = g.asset_id
        WHERE g.end_date IS NULL AND l.is_active = 1 AND l.dev_test_only = 1
        """;

    // People disabled in Entra ID (manual people have account_enabled NULL) or offboarded in Deckard.
    private const string PeopleSql = """
        SELECT p.id AS person_id, p.display_name AS name,
               CAST(CASE WHEN p.source = 'entra' AND p.account_enabled = 0 THEN 1 ELSE 0 END AS bit) AS account_disabled,
               done.effective_date AS offboarded_on,
               CAST(CASE WHEN EXISTS (SELECT 1 FROM offboarding o WHERE o.person_id = p.id AND o.status = 'open') THEN 1 ELSE 0 END AS bit)
                   AS has_open_offboarding
        FROM person p
        OUTER APPLY (SELECT o.effective_date FROM offboarding o
                     WHERE o.person_id = p.id AND o.status = 'completed' AND o.reinstated_at IS NULL) done
        WHERE (p.source = 'entra' AND p.account_enabled = 0) OR done.effective_date IS NOT NULL
        """;

    // Everything still granted to a person: assets, licenses granted to the person, accesses.
    private const string PersonItemsSql = """
        SELECT aa.person_id, 'asset' AS kind_text, a.id, a.asset_tag AS name, CAST(0 AS bit) AS from_entra
        FROM asset_assignment aa
        JOIN asset a ON a.id = aa.asset_id
        WHERE aa.end_date IS NULL
        UNION ALL
        SELECT g.person_id, 'license', l.id, l.name, CAST(CASE WHEN g.source = 'entra' THEN 1 ELSE 0 END AS bit)
        FROM license_grant g
        JOIN license l ON l.id = g.license_id
        WHERE g.end_date IS NULL AND g.person_id IS NOT NULL
        UNION ALL
        SELECT ag.person_id, 'access', s.id, CONCAT(s.name, N' · ', ag.account), CAST(0 AS bit)
        FROM access_grant ag
        JOIN access_system s ON s.id = ag.system_id
        WHERE ag.end_date IS NULL
        ORDER BY name, id
        """;

    private sealed class HolderRow
    {
        public long LicenseId { get; init; }
        public string LicenseName { get; init; } = "";
        public long HolderId { get; init; }
        public string HolderName { get; init; } = "";
        public bool HolderDisabled { get; init; }
        public bool HolderOffboarded { get; init; }
    }

    private sealed class TargetRow
    {
        public long LicenseId { get; init; }
        public string KindText { get; init; } = "";
        public long Id { get; init; }
        public string Name { get; init; } = "";
    }

    private sealed class DevTestRow
    {
        public long GrantId { get; init; }
        public long LicenseId { get; init; }
        public string LicenseName { get; init; } = "";
        public bool DevTestOnly { get; init; }
        public long AssetId { get; init; }
        public string AssetTag { get; init; } = "";
        public string? EnvironmentText { get; init; }
    }

    private sealed class PersonRow
    {
        public long PersonId { get; init; }
        public string Name { get; init; } = "";
        public bool AccountDisabled { get; init; }
        public DateOnly? OffboardedOn { get; init; }
        public bool HasOpenOffboarding { get; init; }
    }

    private sealed class ItemRow
    {
        public long PersonId { get; init; }
        public string KindText { get; init; } = "";
        public long Id { get; init; }
        public string Name { get; init; } = "";
        public bool FromEntra { get; init; }
    }

    public static Task<IReadOnlyList<OverAllocatedCandidate>> OverAllocatedAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<OverAllocatedCandidate>>(async (connection, token) =>
            (await connection.QueryAsync<OverAllocatedCandidate>(new CommandDefinition(OverAllocatedSql, cancellationToken: token))).AsList(),
            cancellationToken);

    public static Task<IReadOnlyList<HolderCandidate>> HoldersAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<HolderCandidate>>(async (connection, token) =>
        {
            var holders = await connection.QueryAsync<HolderRow>(new CommandDefinition(HoldersSql, cancellationToken: token));
            var targets = (await connection.QueryAsync<TargetRow>(new CommandDefinition(HolderTargetsSql, cancellationToken: token)))
                .ToLookup(t => t.LicenseId);
            return holders
                .Select(h => new HolderCandidate(
                    h.LicenseId, h.LicenseName, h.HolderId, h.HolderName, h.HolderDisabled, h.HolderOffboarded,
                    targets[h.LicenseId].Select(t => new GrantTarget(EnumText.Parse<GrantTargetKind>(t.KindText), t.Id, t.Name)).ToList()))
                .ToList();
        }, cancellationToken);

    public static Task<IReadOnlyList<DevTestGrant>> DevTestGrantsAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<DevTestGrant>>(async (connection, token) =>
            (await connection.QueryAsync<DevTestRow>(new CommandDefinition(DevTestGrantsSql, cancellationToken: token)))
                .Select(g => new DevTestGrant(
                    g.GrantId, g.LicenseId, g.LicenseName, g.DevTestOnly, g.AssetId, g.AssetTag,
                    EnumText.ParseOrNull<ServerEnvironment>(g.EnvironmentText)))
                .ToList(),
            cancellationToken);

    public static Task<IReadOnlyList<PersonCandidate>> PeopleWithItemsAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<PersonCandidate>>(async (connection, token) =>
        {
            var people = await connection.QueryAsync<PersonRow>(new CommandDefinition(PeopleSql, cancellationToken: token));
            var items = (await connection.QueryAsync<ItemRow>(new CommandDefinition(PersonItemsSql, cancellationToken: token)))
                .ToLookup(i => i.PersonId);
            return people
                .Select(p => new PersonCandidate(
                    p.PersonId, p.Name, p.AccountDisabled, p.OffboardedOn, p.HasOpenOffboarding,
                    items[p.PersonId].Select(i => new PersonItem(EnumText.Parse<PersonItemKind>(i.KindText), i.Id, i.Name, i.FromEntra)).ToList()))
                .ToList();
        }, cancellationToken);

    public static Task<LastSyncRun?> LastSyncRunAsync(Db db, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<LastSyncRun>(new CommandDefinition(LastSyncRunSql, cancellationToken: token)),
            cancellationToken);
}
