using Dapper;
using Deckard.Core.Licenses;
using Deckard.Core.Sync;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <summary>A license or package with its computed usage (v_license_usage).</summary>
public sealed class LicenseRow
{
    public long Id { get; init; }
    public string KindText { get; init; } = "";
    public LicenseKind Kind => EnumText.Parse<LicenseKind>(KindText);
    public long? ParentId { get; init; }
    public string? ParentName { get; init; }
    public string Name { get; init; } = "";
    public string? Vendor { get; init; }
    public string? MetricText { get; init; }
    public LicenseMetric? Metric => EnumText.ParseOrNull<LicenseMetric>(MetricText);
    public int? Quantity { get; init; }
    public string? OriginText { get; init; }
    public LicenseOrigin? Origin => EnumText.ParseOrNull<LicenseOrigin>(OriginText);
    public string? BillingText { get; init; }
    public LicenseBilling? Billing => EnumText.ParseOrNull<LicenseBilling>(BillingText);
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public DateOnly? NextBillingDate { get; init; }
    public decimal? Cost { get; init; }
    public string? CostPeriodText { get; init; }
    public CostPeriod? CostPeriod => EnumText.ParseOrNull<CostPeriod>(CostPeriodText);
    public string? Contract { get; init; }
    public string? PortalUrl { get; init; }
    public long? HolderPersonId { get; init; }
    public string? HolderName { get; init; }
    public bool DevTestOnly { get; init; }
    public bool IsActive { get; init; }
    public string SourceText { get; init; } = "";
    public LicenseSource Source => EnumText.Parse<LicenseSource>(SourceText);
    public string? SkuPartNumber { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public int? Consumed { get; init; }
    public int? Available { get; init; }
    public DateOnly? EffectiveEndDate { get; init; }
    public bool EndDateInherited { get; init; }
    public bool OverAllocated { get; init; }
    public int UnassignedPaidSeats { get; init; }

    public LicenseFields Fields => new(ParentId, Name, Vendor, Metric, Quantity, Origin, Billing, StartDate, EndDate, NextBillingDate,
        Cost, CostPeriod, Contract, PortalUrl, HolderPersonId, DevTestOnly, Notes);
}

public sealed class LicenseGrantRow
{
    public long Id { get; init; }
    public long LicenseId { get; init; }
    public string LicenseName { get; init; } = "";
    public string? LicenseMetricText { get; init; }
    public LicenseMetric? LicenseMetric => EnumText.ParseOrNull<LicenseMetric>(LicenseMetricText);
    public bool LicenseDevTestOnly { get; init; }
    public long? PersonId { get; init; }
    public long? AssetId { get; init; }
    public string TargetName { get; init; } = "";
    public int? Units { get; init; }
    public string SourceText { get; init; } = "";
    public LicenseSource Source => EnumText.Parse<LicenseSource>(SourceText);
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? EndReasonText { get; init; }
    public GrantEndReason? EndReason => EnumText.ParseOrNull<GrantEndReason>(EndReasonText);
    public string? Note { get; init; }
    public string CreatedBy { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public string? ClosedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
}

public sealed record M365SyncState(
    IReadOnlyList<SyncLicense> Licenses,
    IReadOnlyList<SyncGrant> OpenGrants,
    IReadOnlyDictionary<Guid, long> PersonIdByObjectId);

public sealed record HeldLicenseRow(LicenseRow License, IReadOnlyList<LicenseGrantRow> OpenGrants);

public sealed record PersonLicensesRow(
    IReadOnlyList<LicenseGrantRow> Open,
    IReadOnlyList<LicenseGrantRow> Past,
    IReadOnlyList<HeldLicenseRow> Held);

public sealed record HostCoverageRow(long HostId, string HostAssetTag, IReadOnlyList<LicenseGrantRow> Grants);

public sealed record AssetLicensesRow(
    IReadOnlyList<LicenseGrantRow> Open,
    IReadOnlyList<LicenseGrantRow> Past,
    HostCoverageRow? CoveredByHost);

public sealed record LicenseChildRow(LicenseRow License, IReadOnlyList<LicenseGrantRow> OpenGrants);

/// <summary>Children are filled for a package only: each one with its usage and open grants (FR-035).</summary>
public sealed record LicenseDetailRow(
    LicenseRow License,
    IReadOnlyList<LicenseChildRow> Children,
    IReadOnlyList<LicenseGrantRow> OpenGrants,
    IReadOnlyList<LicenseGrantRow> ClosedGrants);

/// <summary>
/// Licenses and packages. Usage is read from v_license_usage, never stored (research R3). Registrations are
/// deactivated, never deleted.
/// </summary>
public sealed class LicenseStore(Db db, TimeProvider time)
{
    public const string HolderNotFound = "O titular informado não existe.";

    private const string SelectLicense = """
        SELECT l.id, l.kind AS kind_text, l.parent_id, p.name AS parent_name, l.name, l.vendor, l.metric AS metric_text,
               l.quantity, l.origin AS origin_text, l.billing AS billing_text, l.start_date, l.end_date, l.next_billing_date,
               l.cost, l.cost_period AS cost_period_text, l.contract, l.portal_url, l.holder_person_id, h.display_name AS holder_name,
               l.dev_test_only, l.is_active, l.source AS source_text, l.sku_part_number, l.notes, l.created_at, l.updated_at,
               u.consumed, u.available, u.effective_end_date, u.end_date_inherited, u.over_allocated, u.unassigned_paid_seats
        FROM license l
        JOIN v_license_usage u ON u.license_id = l.id
        LEFT JOIN license p ON p.id = l.parent_id
        LEFT JOIN person h ON h.id = l.holder_person_id
        """;

    public const string SelectGrant = """
        SELECT g.id, g.license_id, l.name AS license_name, l.metric AS license_metric_text, l.dev_test_only AS license_dev_test_only,
               g.person_id, g.asset_id, COALESCE(p.display_name, a.asset_tag) AS target_name, g.units, g.source AS source_text,
               g.start_date, g.end_date, g.end_reason AS end_reason_text, g.note, g.created_by, g.created_at, g.closed_by, g.closed_at
        FROM license_grant g
        JOIN license l ON l.id = g.license_id
        LEFT JOIN person p ON p.id = g.person_id
        LEFT JOIN asset a ON a.id = g.asset_id
        """;

    private const string ListSql = SelectLicense + " ORDER BY l.name";
    private const string GetSql = SelectLicense + " WHERE l.id = @Id";
    private const string GrantsOfLicenseSql = SelectGrant + " WHERE g.license_id = @Id ORDER BY g.start_date, g.id";
    private const string GetGrantSql = SelectGrant + " WHERE g.id = @Id";
    private const string ChildrenSql = SelectLicense + " WHERE l.parent_id = @Id ORDER BY l.name";
    private const string ChildOpenGrantsSql = SelectGrant + " WHERE l.parent_id = @Id AND g.end_date IS NULL ORDER BY g.start_date, g.id";

    private const string LockSql = """
        SELECT id, kind AS kind_text, source AS source_text, parent_id, holder_person_id, is_active
        FROM license WITH (UPDLOCK, ROWLOCK) WHERE id = @Id
        """;

    private const string ParentSql = "SELECT kind AS kind_text, is_active FROM license WHERE id = @Id";
    private const string PersonExistsSql = "SELECT COUNT(*) FROM person WHERE id = @Id";
    private const string OpenGrantCountSql = "SELECT COUNT(*) FROM license_grant WHERE license_id = @Id AND end_date IS NULL";
    private const string ActiveChildrenSql = "SELECT COUNT(*) FROM license WHERE parent_id = @Id AND is_active = 1";

    private const string InsertSql = """
        INSERT INTO license (kind, parent_id, name, vendor, metric, quantity, origin, billing, start_date, end_date, next_billing_date,
                             cost, cost_period, contract, portal_url, holder_person_id, dev_test_only, source, notes, created_at, updated_at)
        OUTPUT INSERTED.id
        VALUES (@Kind, @ParentId, @Name, @Vendor, @Metric, @Quantity, @Origin, @Billing, @StartDate, @EndDate, @NextBillingDate,
                @Cost, @CostPeriod, @Contract, @PortalUrl, @HolderPersonId, @DevTestOnly, 'manual', @Notes, @Now, @Now)
        """;

    private const string UpdateSql = """
        UPDATE license
        SET parent_id = @ParentId, name = @Name, vendor = @Vendor, metric = @Metric, quantity = @Quantity, origin = @Origin,
            billing = @Billing, start_date = @StartDate, end_date = @EndDate, next_billing_date = @NextBillingDate, cost = @Cost,
            cost_period = @CostPeriod, contract = @Contract, portal_url = @PortalUrl, holder_person_id = @HolderPersonId,
            dev_test_only = @DevTestOnly, notes = @Notes, updated_at = @Now
        WHERE id = @Id
        """;

    private const string SetActiveSql = "UPDATE license SET is_active = @IsActive, updated_at = @Now WHERE id = @Id";

    private const string CloseOpenGrantsSql = """
        UPDATE license_grant
        SET end_date = CASE WHEN start_date > @Today THEN start_date ELSE @Today END,
            end_reason = 'license_deactivated', closed_by = @User, closed_at = @Now
        WHERE license_id = @Id AND end_date IS NULL
        """;

    private const string PersonExistsByIdSql = "SELECT COUNT(*) FROM person WHERE id = @Id";
    private const string GrantsOfPersonSql = SelectGrant + " WHERE g.person_id = @Id ORDER BY g.start_date, g.id";
    private const string HeldLicensesSql = SelectLicense + " WHERE l.holder_person_id = @Id ORDER BY l.name";
    private const string HeldOpenGrantsSql = SelectGrant + " WHERE l.holder_person_id = @Id AND g.end_date IS NULL ORDER BY g.start_date, g.id";

    private const string AssetHostSql = """
        SELECT a.type AS type_text, a.host_asset_id, h.asset_tag AS host_asset_tag
        FROM asset a LEFT JOIN asset h ON h.id = a.host_asset_id
        WHERE a.id = @Id
        """;

    private const string GrantsOfAssetSql = SelectGrant + " WHERE g.asset_id = @Id ORDER BY g.start_date, g.id";
    private const string HostPerCoreGrantsSql = SelectGrant + """
         WHERE g.asset_id = @Id AND g.end_date IS NULL AND l.metric = 'per_core' ORDER BY l.name
        """;

    private const string SyncLicensesSql = "SELECT id, sku_part_number, name, quantity, is_active FROM license WHERE source = 'entra'";

    private const string SyncGrantsSql = """
        SELECT id, license_id, person_id, start_date FROM license_grant WHERE source = 'entra' AND end_date IS NULL
        """;

    private const string SyncPeopleSql = "SELECT id, entra_object_id FROM person WHERE entra_object_id IS NOT NULL";

    private const string InsertEntraLicenseSql = """
        INSERT INTO license (kind, name, vendor, metric, quantity, origin, billing, source, sku_part_number, sku_id, created_at, updated_at)
        OUTPUT INSERTED.id
        VALUES ('license', @Name, N'Microsoft', 'per_person', @Quantity, 'subscription', 'per_seat', 'entra', @SkuPartNumber, @SkuId, @Now, @Now)
        """;

    private const string UpdateEntraLicenseSql = """
        UPDATE license SET name = @Name, quantity = @Quantity, is_active = @IsActive, updated_at = @Now WHERE id = @Id
        """;

    private const string CloseSyncGrantSql = """
        UPDATE license_grant SET end_date = @EndDate, end_reason = 'sync', closed_by = @User, closed_at = @Now
        WHERE id = @Id AND end_date IS NULL
        """;

    private const string OpenSyncGrantSql = """
        INSERT INTO license_grant (license_id, person_id, source, start_date, created_by, created_at)
        VALUES (@LicenseId, @PersonId, 'entra', @Start, @User, @Now)
        """;

    public Task<IReadOnlyList<LicenseRow>> ListAsync(CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<LicenseRow>>(async (connection, token) =>
            (await connection.QueryAsync<LicenseRow>(new CommandDefinition(ListSql, cancellationToken: token))).AsList(),
            cancellationToken);

    /// <summary>The license and its usage, without grants.</summary>
    public Task<LicenseRow?> GetRowAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<LicenseRow>(new CommandDefinition(GetSql, new { Id = id }, cancellationToken: token)),
            cancellationToken);

    public Task<LicenseDetailRow?> GetAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync<LicenseDetailRow?>(async (connection, token) =>
        {
            var license = await connection.QuerySingleOrDefaultAsync<LicenseRow>(new CommandDefinition(GetSql, new { Id = id }, cancellationToken: token));
            if (license is null)
            {
                return null;
            }

            var grants = (await connection.QueryAsync<LicenseGrantRow>(new CommandDefinition(GrantsOfLicenseSql, new { Id = id }, cancellationToken: token))).AsList();
            var children = new List<LicenseChildRow>();
            if (license.Kind == LicenseKind.Package)
            {
                var childRows = await connection.QueryAsync<LicenseRow>(new CommandDefinition(ChildrenSql, new { Id = id }, cancellationToken: token));
                var childGrants = (await connection.QueryAsync<LicenseGrantRow>(new CommandDefinition(ChildOpenGrantsSql, new { Id = id }, cancellationToken: token)))
                    .ToLookup(g => g.LicenseId);
                children.AddRange(childRows.Select(c => new LicenseChildRow(c, childGrants[c.Id].ToList())));
            }

            return new LicenseDetailRow(
                license, children, grants.Where(g => g.EndDate is null).ToList(), grants.Where(g => g.EndDate is not null).ToList());
        }, cancellationToken);

    /// <summary>Null when the person does not exist. Corrections stay out of the past grants (FR-018).</summary>
    public Task<PersonLicensesRow?> GetForPersonAsync(long personId, CancellationToken cancellationToken) =>
        db.ReadAsync<PersonLicensesRow?>(async (connection, token) =>
        {
            Task<IEnumerable<T>> Query<T>(string sql) =>
                connection.QueryAsync<T>(new CommandDefinition(sql, new { Id = personId }, cancellationToken: token));

            if (await connection.ExecuteScalarAsync<int>(new CommandDefinition(PersonExistsByIdSql, new { Id = personId }, cancellationToken: token)) == 0)
            {
                return null;
            }

            var grants = (await Query<LicenseGrantRow>(GrantsOfPersonSql)).AsList();
            var heldGrants = (await Query<LicenseGrantRow>(HeldOpenGrantsSql)).ToLookup(g => g.LicenseId);
            var held = (await Query<LicenseRow>(HeldLicensesSql)).Select(l => new HeldLicenseRow(l, heldGrants[l.Id].ToList())).ToList();
            return new PersonLicensesRow(
                grants.Where(g => g.EndDate is null).ToList(),
                grants.Where(g => g.EndDate is not null && g.EndReason != GrantEndReason.Correction).ToList(),
                held);
        }, cancellationToken);

    /// <summary>
    /// Null when the asset does not exist. A virtual server with a host also gets the host's open per-core
    /// grants, shown as "covered by the host" and never counted (research R10).
    /// </summary>
    public Task<AssetLicensesRow?> GetForAssetAsync(long assetId, CancellationToken cancellationToken) =>
        db.ReadAsync<AssetLicensesRow?>(async (connection, token) =>
        {
            var asset = await connection.QuerySingleOrDefaultAsync<AssetHostRow>(new CommandDefinition(AssetHostSql, new { Id = assetId }, cancellationToken: token));
            if (asset is null)
            {
                return null;
            }

            var grants = (await connection.QueryAsync<LicenseGrantRow>(new CommandDefinition(GrantsOfAssetSql, new { Id = assetId }, cancellationToken: token))).AsList();
            HostCoverageRow? covered = null;
            if (asset.TypeText == "virtual_server" && asset.HostAssetId is { } hostId)
            {
                var hostGrants = await connection.QueryAsync<LicenseGrantRow>(new CommandDefinition(HostPerCoreGrantsSql, new { Id = hostId }, cancellationToken: token));
                covered = new HostCoverageRow(hostId, asset.HostAssetTag!, hostGrants.AsList());
            }

            return new AssetLicensesRow(
                grants.Where(g => g.EndDate is null).ToList(),
                grants.Where(g => g.EndDate is not null && g.EndReason != GrantEndReason.Correction).ToList(),
                covered);
        }, cancellationToken);

    public Task<LicenseGrantRow?> GetGrantAsync(long grantId, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<LicenseGrantRow>(new CommandDefinition(GetGrantSql, new { Id = grantId }, cancellationToken: token)),
            cancellationToken);

    public Task<WriteResult> InsertAsync(LicenseKind kind, LicenseFields fields, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var ctx = new Context(connection, transaction, token);
            if (await ctx.CheckReferencesAsync(kind, fields, previous: null) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            var parameters = Parameters(fields, time.GetUtcNow());
            parameters.Add("Kind", EnumText.Of(kind));
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(InsertSql, parameters, transaction, cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    public Task<WriteResult> UpdateAsync(long id, LicenseFields fields, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var ctx = new Context(connection, transaction, token);
            var locked = await ctx.LockAsync(id);
            if (locked is null) return WriteResult.NotFound;

            var current = await connection.QuerySingleAsync<LicenseRow>(new CommandDefinition(GetSql, new { Id = id }, transaction, cancellationToken: token));
            var hasOpenGrants = await ctx.CountAsync(OpenGrantCountSql, id) > 0;
            if (LicenseEditRules.CheckUpdate(locked.Source, hasOpenGrants, current.Fields, fields) is { } editRefusal)
            {
                return WriteResult.Conflict(editRefusal);
            }

            if (await ctx.CheckReferencesAsync(locked.Kind, fields, current.Fields) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            var parameters = Parameters(fields, time.GetUtcNow());
            parameters.Add("Id", id);
            await connection.ExecuteAsync(new CommandDefinition(UpdateSql, parameters, transaction, cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>Ends the open grants with "license_deactivated" in the same transaction (FR-025).</summary>
    public Task<WriteResult> DeactivateAsync(long id, DateOnly today, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var ctx = new Context(connection, transaction, token);
            var locked = await ctx.LockAsync(id);
            if (locked is null) return WriteResult.NotFound;

            var activeChildren = await ctx.CountAsync(ActiveChildrenSql, id);
            if (LicenseRules.CheckDeactivate(locked.Source, locked.Kind, activeChildren) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            var now = time.GetUtcNow();
            await connection.ExecuteAsync(new CommandDefinition(
                CloseOpenGrantsSql, new { Id = id, Today = today, User = user, Now = now }, transaction, cancellationToken: token));
            await connection.ExecuteAsync(new CommandDefinition(
                SetActiveSql, new { Id = id, IsActive = false, Now = now }, transaction, cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>Grants ended by the deactivation stay ended.</summary>
    public Task<WriteResult> ReactivateAsync(long id, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var locked = await new Context(connection, transaction, token).LockAsync(id);
            if (locked is null) return WriteResult.NotFound;
            if (LicenseRules.CheckReactivate(locked.Source) is { } refusal) return WriteResult.Conflict(refusal);

            await connection.ExecuteAsync(new CommandDefinition(
                SetActiveSql, new { Id = id, IsActive = true, Now = time.GetUtcNow() }, transaction, cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>What the Microsoft 365 sync compares with Entra ID, read inside the sync transaction.</summary>
    public static async Task<M365SyncState> ListForSyncAsync(SqlConnection connection, SqlTransaction transaction, CancellationToken token)
    {
        var licenses = await connection.QueryAsync<SyncLicenseRow>(new CommandDefinition(SyncLicensesSql, transaction: transaction, cancellationToken: token));
        var grants = await connection.QueryAsync<SyncGrantRow>(new CommandDefinition(SyncGrantsSql, transaction: transaction, cancellationToken: token));
        var people = await connection.QueryAsync<SyncPersonRow>(new CommandDefinition(SyncPeopleSql, transaction: transaction, cancellationToken: token));
        return new M365SyncState(
            licenses.Select(l => new SyncLicense(l.Id, l.SkuPartNumber, l.Name, l.Quantity, l.IsActive)).ToList(),
            grants.Select(g => new SyncGrant(g.Id, g.LicenseId, g.PersonId, g.StartDate)).ToList(),
            people.ToDictionary(p => p.EntraObjectId, p => p.Id));
    }

    /// <summary>
    /// Applies the Microsoft 365 plan in the sync transaction. Only the fields the sync owns are written;
    /// grants record the user who triggered the run as author (data-model "license_grant").
    /// </summary>
    public static async Task ApplyM365PlanAsync(
        M365SyncPlan plan, M365SyncState state, DateOnly today, string user, DateTimeOffset now,
        SqlConnection connection, SqlTransaction transaction, CancellationToken token)
    {
        Task Execute(string sql, object parameters) =>
            connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: token));

        var idByPart = state.Licenses.ToDictionary(l => l.SkuPartNumber, l => l.Id);
        foreach (var create in plan.Creates)
        {
            idByPart[create.SkuPartNumber] = await connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertEntraLicenseSql,
                new { create.Name, create.Quantity, create.SkuPartNumber, create.SkuId, Now = now },
                transaction,
                cancellationToken: token));
        }

        foreach (var update in plan.Updates)
        {
            await Execute(UpdateEntraLicenseSql, new { Id = update.LicenseId, update.Name, update.Quantity, update.IsActive, Now = now });
        }

        foreach (var close in plan.Closes)
        {
            await Execute(CloseSyncGrantSql, new { Id = close.GrantId, close.EndDate, User = user, Now = now });
        }

        foreach (var open in plan.Opens)
        {
            await Execute(OpenSyncGrantSql, new { LicenseId = idByPart[open.SkuPartNumber], open.PersonId, Start = today, User = user, Now = now });
        }
    }

    private static DynamicParameters Parameters(LicenseFields f, DateTimeOffset now)
    {
        var parameters = new DynamicParameters(new
        {
            f.ParentId,
            Name = f.Name.Trim(),
            Vendor = f.Vendor?.Trim(),
            Metric = EnumText.Of(f.Metric),
            f.Quantity,
            Origin = EnumText.Of(f.Origin),
            Billing = EnumText.Of(f.Billing),
            f.StartDate,
            f.EndDate,
            f.NextBillingDate,
            f.Cost,
            CostPeriod = EnumText.Of(f.CostPeriod),
            Contract = f.Contract?.Trim(),
            PortalUrl = f.PortalUrl?.Trim(),
            f.HolderPersonId,
            f.DevTestOnly,
            f.Notes,
            Now = now,
        });
        return parameters;
    }

    private sealed class AssetHostRow
    {
        public string TypeText { get; init; } = "";
        public long? HostAssetId { get; init; }
        public string? HostAssetTag { get; init; }
    }

    private sealed class SyncLicenseRow
    {
        public long Id { get; init; }
        public string SkuPartNumber { get; init; } = "";
        public string Name { get; init; } = "";
        public int? Quantity { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class SyncGrantRow
    {
        public long Id { get; init; }
        public long LicenseId { get; init; }
        public long PersonId { get; init; }
        public DateOnly StartDate { get; init; }
    }

    private sealed class SyncPersonRow
    {
        public long Id { get; init; }
        public Guid EntraObjectId { get; init; }
    }

    private sealed class LockedLicense
    {
        public long Id { get; init; }
        public string KindText { get; init; } = "";
        public LicenseKind Kind => EnumText.Parse<LicenseKind>(KindText);
        public string SourceText { get; init; } = "";
        public LicenseSource Source => EnumText.Parse<LicenseSource>(SourceText);
        public long? ParentId { get; init; }
        public long? HolderPersonId { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class ParentRow
    {
        public string KindText { get; init; } = "";
        public bool IsActive { get; init; }
    }

    private sealed class Context(SqlConnection connection, SqlTransaction transaction, CancellationToken token)
    {
        public Task<LockedLicense?> LockAsync(long id) =>
            connection.QuerySingleOrDefaultAsync<LockedLicense>(new CommandDefinition(LockSql, new { Id = id }, transaction, cancellationToken: token));

        public Task<int> CountAsync(string sql, long id) =>
            connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Id = id }, transaction, cancellationToken: token));

        /// <summary>The parent and the holder are checked only when they change.</summary>
        public async Task<string?> CheckReferencesAsync(LicenseKind kind, LicenseFields fields, LicenseFields? previous)
        {
            if (fields.ParentId != previous?.ParentId || kind == LicenseKind.Package)
            {
                ParentState? parent = null;
                if (fields.ParentId is { } parentId)
                {
                    var row = await connection.QuerySingleOrDefaultAsync<ParentRow>(
                        new CommandDefinition(ParentSql, new { Id = parentId }, transaction, cancellationToken: token));
                    parent = row is null ? null : new ParentState(EnumText.Parse<LicenseKind>(row.KindText), row.IsActive);
                }

                if (LicenseRules.CheckParent(kind, fields.ParentId, parent) is { } refusal) return refusal;
            }

            if (fields.HolderPersonId is { } holderId && holderId != previous?.HolderPersonId
                && await CountAsync(PersonExistsSql, holderId) == 0)
            {
                return HolderNotFound;
            }

            return null;
        }
    }
}
