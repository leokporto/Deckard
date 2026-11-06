using Dapper;
using Deckard.Core.Licenses;
using Deckard.Core.Offboarding;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

public sealed class OffboardingRow
{
    public long Id { get; init; }
    public long PersonId { get; init; }
    public string PersonName { get; init; } = "";
    public string StatusText { get; init; } = "";
    public OffboardingStatus Status => EnumText.Parse<OffboardingStatus>(StatusText);
    public DateOnly? EffectiveDate { get; init; }
    public string OpenedBy { get; init; } = "";
    public DateTimeOffset OpenedAt { get; init; }
    public DateTimeOffset ChecklistGeneratedAt { get; init; }
    public string? ClosedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public string? ReinstatedBy { get; init; }
    public DateTimeOffset? ReinstatedAt { get; init; }
    public int ResolvedCount { get; init; }
    public int TaskCount { get; init; }
}

public sealed class OffboardingTaskRow
{
    public long Id { get; init; }
    public long OffboardingId { get; init; }
    public string KindText { get; init; } = "";
    public OffboardingTaskKind Kind => EnumText.Parse<OffboardingTaskKind>(KindText);
    public long? AssetAssignmentId { get; init; }
    public long? LicenseGrantId { get; init; }
    public long? AccessGrantId { get; init; }
    public long? LicenseId { get; init; }
    public long ItemId => AssetAssignmentId ?? LicenseGrantId ?? AccessGrantId ?? LicenseId ?? 0;
    public string Label { get; init; } = "";
    public bool IsOpen { get; init; }
    public string? LicenseSourceText { get; init; }
    public LicenseSource? LicenseSource => EnumText.ParseOrNull<LicenseSource>(LicenseSourceText);
    public DateOnly? DueDate { get; init; }
    public string StatusText { get; init; } = "";
    public OffboardingTaskStatus Status => EnumText.Parse<OffboardingTaskStatus>(StatusText);
    public string? Justification { get; init; }
    public string? ResolvedBy { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <param name="Missing">Items granted to the person that have no task yet (research R4).</param>
public sealed record OffboardingDetailRow(OffboardingRow Offboarding, IReadOnlyList<OffboardingTaskRow> Tasks, IReadOnlyList<PlannedTask> Missing)
{
    public bool CanComplete => Tasks.All(t => t.Status != OffboardingTaskStatus.Pending) && Missing.Count == 0;
}

/// <summary>Reads of offboardings and checklists, and the open items of a person (research R4).</summary>
public sealed class OffboardingStore(Db db)
{
    // "NB-0042 · Dell Latitude 5440"; the tag alone when there is neither manufacturer nor model.
    internal const string AssetLabel = """
        a.asset_tag + ISNULL(N' · ' + NULLIF(LTRIM(RTRIM(ISNULL(a.manufacturer, N'') + N' ' + ISNULL(a.model, N''))), N''), N'')
        """;

    private const string OpenAssignmentsSql = $"""
        SELECT aa.id, aa.start_date, {AssetLabel} AS label
        FROM asset_assignment aa JOIN asset a ON a.id = aa.asset_id
        WHERE aa.person_id = @Id AND aa.end_date IS NULL
        ORDER BY aa.id
        """;

    // Grants to the person only: grants to assets follow the asset (FR-010).
    private const string OpenGrantsSql = """
        SELECT lg.id, lg.start_date, l.name AS label, l.id AS license_id, l.billing AS billing_text, l.next_billing_date,
               l.source AS source_text
        FROM license_grant lg JOIN license l ON l.id = lg.license_id
        WHERE lg.person_id = @Id AND lg.end_date IS NULL
        ORDER BY lg.id
        """;

    private const string OpenAccessesSql = """
        SELECT g.id, g.start_date, s.name + N' · ' + g.account AS label
        FROM access_grant g JOIN access_system s ON s.id = g.system_id
        WHERE g.person_id = @Id AND g.end_date IS NULL
        ORDER BY g.id
        """;

    private const string HeldLicensesSql = """
        SELECT l.id, l.name AS label FROM license l WHERE l.holder_person_id = @Id AND l.is_active = 1 ORDER BY l.id
        """;

    private const string OffboardingColumns = """
        o.id, o.person_id, p.display_name AS person_name, o.status AS status_text, o.effective_date, o.opened_by, o.opened_at,
        o.checklist_generated_at, o.closed_by, o.closed_at, o.reinstated_by, o.reinstated_at,
        (SELECT COUNT(*) FROM offboarding_task t WHERE t.offboarding_id = o.id AND t.status <> 'pending') AS resolved_count,
        (SELECT COUNT(*) FROM offboarding_task t WHERE t.offboarding_id = o.id) AS task_count
        FROM offboarding o JOIN person p ON p.id = o.person_id
        """;

    private const string OffboardingSql = $"SELECT {OffboardingColumns} WHERE o.id = @Id";

    private const string OffboardingsOfPersonSql = $"SELECT {OffboardingColumns} WHERE o.person_id = @Id ORDER BY o.opened_at DESC, o.id DESC";

    // The label and "still open" of each task come from the item it references (FR-016).
    private const string TaskColumns = $"""
        t.id, t.offboarding_id, t.kind AS kind_text, t.asset_assignment_id, t.license_grant_id, t.access_grant_id, t.license_id,
        t.due_date, t.status AS status_text, t.justification, t.resolved_by, t.resolved_at, t.created_at,
        COALESCE({AssetLabel}, gl.name, s.name + N' · ' + ag.account, hl.name) AS label,
        CAST(CASE
            WHEN t.asset_assignment_id IS NOT NULL THEN CASE WHEN aa.end_date IS NULL THEN 1 ELSE 0 END
            WHEN t.license_grant_id IS NOT NULL THEN CASE WHEN lg.end_date IS NULL THEN 1 ELSE 0 END
            WHEN t.access_grant_id IS NOT NULL THEN CASE WHEN ag.end_date IS NULL THEN 1 ELSE 0 END
            ELSE CASE WHEN hl.holder_person_id = o.person_id AND hl.is_active = 1 THEN 1 ELSE 0 END
        END AS bit) AS is_open,
        CASE WHEN t.kind = 'reduce_seat' THEN gl.source END AS license_source_text
        FROM offboarding_task t
        JOIN offboarding o ON o.id = t.offboarding_id
        LEFT JOIN asset_assignment aa ON aa.id = t.asset_assignment_id
        LEFT JOIN asset a ON a.id = aa.asset_id
        LEFT JOIN license_grant lg ON lg.id = t.license_grant_id
        LEFT JOIN license gl ON gl.id = lg.license_id
        LEFT JOIN access_grant ag ON ag.id = t.access_grant_id
        LEFT JOIN access_system s ON s.id = ag.system_id
        LEFT JOIN license hl ON hl.id = t.license_id
        """;

    private const string TasksSql = $"SELECT {TaskColumns} WHERE t.offboarding_id = @Id ORDER BY t.id";

    private const string TaskSql = $"SELECT {TaskColumns} WHERE t.id = @Id";

    private const string PersonExistsSql = "SELECT COUNT(*) FROM person WHERE id = @Id";

    /// <summary>Everything granted to the person right now. Also used inside the write transactions.</summary>
    public static async Task<OpenItems> LoadOpenItemsAsync(
        SqlConnection connection, SqlTransaction? transaction, long personId, CancellationToken token)
    {
        CommandDefinition Command(string sql) => new(sql, new { Id = personId }, transaction, cancellationToken: token);

        var assignments = await connection.QueryAsync<OpenAssignmentRow>(Command(OpenAssignmentsSql));
        var grants = await connection.QueryAsync<OpenGrantRow>(Command(OpenGrantsSql));
        var accesses = await connection.QueryAsync<OpenAccessRow>(Command(OpenAccessesSql));
        var held = await connection.QueryAsync<HeldLicenseRow>(Command(HeldLicensesSql));

        return new OpenItems(
            assignments.Select(a => new OpenAssignment(a.Id, a.StartDate, a.Label)).ToList(),
            grants.Select(g => new OpenPersonGrant(
                g.Id, g.StartDate, g.Label, g.LicenseId, EnumText.ParseOrNull<LicenseBilling>(g.BillingText), g.NextBillingDate,
                EnumText.Parse<LicenseSource>(g.SourceText))).ToList(),
            accesses.Select(a => new OpenAccess(a.Id, a.StartDate, a.Label)).ToList(),
            held.Select(h => new HeldLicense(h.Id, h.Label)).ToList());
    }

    public static async Task<IReadOnlyList<OffboardingTaskRow>> LoadTasksAsync(
        SqlConnection connection, SqlTransaction? transaction, long offboardingId, CancellationToken token) =>
        (await connection.QueryAsync<OffboardingTaskRow>(new CommandDefinition(TasksSql, new { Id = offboardingId }, transaction, cancellationToken: token))).AsList();

    /// <summary>
    /// The checklist with the items still without a task. Only an open offboarding can have missing items:
    /// a closed one is history.
    /// </summary>
    public static async Task<OffboardingDetailRow?> LoadDetailAsync(
        SqlConnection connection, SqlTransaction? transaction, long offboardingId, CancellationToken token)
    {
        var offboarding = await connection.QuerySingleOrDefaultAsync<OffboardingRow>(
            new CommandDefinition(OffboardingSql, new { Id = offboardingId }, transaction, cancellationToken: token));
        if (offboarding is null) return null;

        var tasks = await LoadTasksAsync(connection, transaction, offboardingId, token);
        IReadOnlyList<PlannedTask> missing = [];
        if (offboarding.Status == OffboardingStatus.Open)
        {
            var items = await LoadOpenItemsAsync(connection, transaction, offboarding.PersonId, token);
            missing = OffboardingChecklist.MissingTasks(items, tasks.Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList());
        }

        return new OffboardingDetailRow(offboarding, tasks, missing);
    }

    public Task<OffboardingDetailRow?> GetAsync(long offboardingId, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) => LoadDetailAsync(connection, null, offboardingId, token), cancellationToken);

    public Task<OffboardingTaskRow?> GetTaskAsync(long taskId, CancellationToken cancellationToken) =>
        db.ReadAsync(async (connection, token) =>
            await connection.QuerySingleOrDefaultAsync<OffboardingTaskRow>(new CommandDefinition(TaskSql, new { Id = taskId }, cancellationToken: token)),
            cancellationToken);

    /// <summary>Every offboarding of the person, most recent first; null when the person does not exist.</summary>
    public Task<IReadOnlyList<OffboardingRow>?> ListForPersonAsync(long personId, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<OffboardingRow>?>(async (connection, token) =>
        {
            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(PersonExistsSql, new { Id = personId }, cancellationToken: token));
            if (exists == 0) return null;

            return (await connection.QueryAsync<OffboardingRow>(
                new CommandDefinition(OffboardingsOfPersonSql, new { Id = personId }, cancellationToken: token))).AsList();
        }, cancellationToken);

    private sealed class OpenAssignmentRow
    {
        public long Id { get; init; }
        public DateOnly StartDate { get; init; }
        public string Label { get; init; } = "";
    }

    private sealed class OpenGrantRow
    {
        public long Id { get; init; }
        public DateOnly StartDate { get; init; }
        public string Label { get; init; } = "";
        public long LicenseId { get; init; }
        public string? BillingText { get; init; }
        public DateOnly? NextBillingDate { get; init; }
        public string SourceText { get; init; } = "";
    }

    private sealed class OpenAccessRow
    {
        public long Id { get; init; }
        public DateOnly StartDate { get; init; }
        public string Label { get; init; } = "";
    }

    private sealed class HeldLicenseRow
    {
        public long Id { get; init; }
        public string Label { get; init; } = "";
    }
}
