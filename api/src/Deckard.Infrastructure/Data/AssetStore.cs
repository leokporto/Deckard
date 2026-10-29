using Dapper;
using Deckard.Core.Assets;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

public sealed class AssetRow
{
    public long Id { get; init; }
    public string AssetTag { get; init; } = "";
    public string TypeText { get; init; } = "";
    public AssetType Type => EnumText.Parse<AssetType>(TypeText);
    public string StatusText { get; init; } = "";
    public AssetStatus Status => EnumText.Parse<AssetStatus>(StatusText);
    public string? SerialNumber { get; init; }
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public long? HolderPersonId { get; init; }
    public string? HolderName { get; init; }
    public DateOnly? HolderStartDate { get; init; }
    public DateOnly? PurchaseDate { get; init; }
    public DateOnly? WarrantyEnd { get; init; }
    public string? EnvironmentText { get; init; }
    public ServerEnvironment? Environment => EnumText.ParseOrNull<ServerEnvironment>(EnvironmentText);
    public int? CpuCores { get; init; }
    public long? HostAssetId { get; init; }
    public string? HostAssetTag { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<AssetRefRow> HostedVms { get; set; } = [];
}

public sealed class AssetRefRow
{
    public long Id { get; init; }
    public string AssetTag { get; init; } = "";
}

public sealed class TimelineAssignmentRow
{
    public long Id { get; init; }
    public long PersonId { get; init; }
    public string DisplayName { get; init; } = "";
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? EndReasonText { get; init; }
    public AssignmentEndReason? EndReason => EnumText.ParseOrNull<AssignmentEndReason>(EndReasonText);
    public string? Note { get; init; }
    public string CreatedBy { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public string? ClosedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
}

public sealed class TimelineStatusChangeRow
{
    public long Id { get; init; }
    public string? FromStatusText { get; init; }
    public AssetStatus? FromStatus => EnumText.ParseOrNull<AssetStatus>(FromStatusText);
    public string ToStatusText { get; init; } = "";
    public AssetStatus ToStatus => EnumText.Parse<AssetStatus>(ToStatusText);
    public DateOnly EffectiveDate { get; init; }
    public string? Note { get; init; }
    public string CreatedBy { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record AssetTimeline(IReadOnlyList<TimelineAssignmentRow> Assignments, IReadOnlyList<TimelineStatusChangeRow> StatusChanges);

public sealed record AssetFields(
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

public sealed class AssetStore(Db db, TimeProvider time)
{
    public const string HostMustBePhysical = "O hospedeiro deve ser um servidor físico cadastrado.";

    private const string SelectAsset = """
        SELECT a.id, a.asset_tag, a.type AS type_text, a.status AS status_text, a.serial_number, a.manufacturer, a.model,
               h.person_id AS holder_person_id, p.display_name AS holder_name, h.start_date AS holder_start_date,
               a.purchase_date, a.warranty_end, a.environment AS environment_text, a.cpu_cores,
               a.host_asset_id, host.asset_tag AS host_asset_tag, a.notes, a.created_at, a.updated_at
        FROM asset a
        LEFT JOIN asset_assignment h ON h.asset_id = a.id AND h.end_date IS NULL
        LEFT JOIN person p ON p.id = h.person_id
        LEFT JOIN asset host ON host.id = a.host_asset_id
        """;

    private const string ListSql = SelectAsset + " ORDER BY a.asset_tag";
    private const string GetSql = SelectAsset + " WHERE a.id = @Id";
    private const string HostedVmsSql = "SELECT id, asset_tag FROM asset WHERE host_asset_id = @Id ORDER BY asset_tag";
    private const string HostTypeSql = "SELECT type FROM asset WHERE id = @Id";
    private const string ExistsSql = "SELECT COUNT(*) FROM asset WHERE id = @Id";

    private const string TimelineAssignmentsSql = """
        SELECT a.id, a.person_id, p.display_name, a.start_date, a.end_date, a.end_reason AS end_reason_text, a.note,
               a.created_by, a.created_at, a.closed_by, a.closed_at
        FROM asset_assignment a
        JOIN person p ON p.id = a.person_id
        WHERE a.asset_id = @Id
        ORDER BY a.start_date, a.created_at
        """;

    private const string TimelineStatusChangesSql = """
        SELECT id, from_status AS from_status_text, to_status AS to_status_text, effective_date, note, created_by, created_at
        FROM asset_status_change
        WHERE asset_id = @Id
        ORDER BY effective_date, created_at
        """;

    private const string InsertSql = """
        INSERT INTO asset (asset_tag, type, status, serial_number, manufacturer, model, purchase_date, warranty_end,
                           environment, cpu_cores, host_asset_id, notes, created_at, updated_at)
        OUTPUT INSERTED.id
        VALUES (@AssetTag, @Type, 'in_stock', @SerialNumber, @Manufacturer, @Model, @PurchaseDate, @WarrantyEnd,
                @Environment, @CpuCores, @HostAssetId, @Notes, @Now, @Now)
        """;

    private const string InsertCreatedStatusSql = """
        INSERT INTO asset_status_change (asset_id, from_status, to_status, effective_date, created_by, created_at)
        VALUES (@AssetId, NULL, 'in_stock', @EffectiveDate, @User, @Now)
        """;

    private const string UpdateSql = """
        UPDATE asset
        SET asset_tag = @AssetTag, serial_number = @SerialNumber, manufacturer = @Manufacturer, model = @Model,
            purchase_date = @PurchaseDate, warranty_end = @WarrantyEnd, environment = @Environment,
            cpu_cores = @CpuCores, host_asset_id = @HostAssetId, notes = @Notes, updated_at = @Now
        WHERE id = @Id
        """;

    public Task<IReadOnlyList<AssetRow>> ListAsync(CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<AssetRow>>(async (connection, token) =>
            (await connection.QueryAsync<AssetRow>(new CommandDefinition(ListSql, cancellationToken: token))).AsList(),
            cancellationToken);

    public Task<AssetRow?> GetAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync(async (connection, token) =>
        {
            var asset = await connection.QuerySingleOrDefaultAsync<AssetRow>(new CommandDefinition(GetSql, new { Id = id }, cancellationToken: token));
            if (asset is not null)
            {
                asset.HostedVms = (await connection.QueryAsync<AssetRefRow>(new CommandDefinition(HostedVmsSql, new { Id = id }, cancellationToken: token))).AsList();
            }

            return asset;
        }, cancellationToken);

    /// <summary>Null when the asset does not exist.</summary>
    public Task<AssetTimeline?> GetTimelineAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync<AssetTimeline?>(async (connection, token) =>
        {
            if (await connection.ExecuteScalarAsync<int>(new CommandDefinition(ExistsSql, new { Id = id }, cancellationToken: token)) == 0)
            {
                return null;
            }

            var assignments = await connection.QueryAsync<TimelineAssignmentRow>(new CommandDefinition(TimelineAssignmentsSql, new { Id = id }, cancellationToken: token));
            var changes = await connection.QueryAsync<TimelineStatusChangeRow>(new CommandDefinition(TimelineStatusChangesSql, new { Id = id }, cancellationToken: token));
            return new AssetTimeline(assignments.AsList(), changes.AsList());
        }, cancellationToken);

    public Task<WriteResult> InsertAsync(AssetType type, AssetFields fields, DateOnly today, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            if (!await HostIsPhysicalAsync(connection, transaction, fields.HostAssetId, token))
            {
                return WriteResult.Conflict(HostMustBePhysical);
            }

            var now = time.GetUtcNow();
            var parameters = new DynamicParameters(Parameters(fields, now));
            parameters.Add("Type", EnumText.Of(type));
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(InsertSql, parameters, transaction, cancellationToken: token));
            await connection.ExecuteAsync(new CommandDefinition(
                InsertCreatedStatusSql,
                new { AssetId = id, EffectiveDate = today, User = user, Now = now },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken);

    public Task<WriteResult> UpdateAsync(long id, AssetFields fields, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            if (!await HostIsPhysicalAsync(connection, transaction, fields.HostAssetId, token))
            {
                return WriteResult.Conflict(HostMustBePhysical);
            }

            var parameters = new DynamicParameters(Parameters(fields, time.GetUtcNow()));
            parameters.Add("Id", id);
            var rows = await connection.ExecuteAsync(new CommandDefinition(UpdateSql, parameters, transaction, cancellationToken: token));
            return rows == 0 ? WriteResult.NotFound : WriteResult.Ok(id);
        }, cancellationToken);

    private static async Task<bool> HostIsPhysicalAsync(SqlConnection connection, SqlTransaction transaction, long? hostId, CancellationToken token)
    {
        if (hostId is null)
        {
            return true;
        }

        var type = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(HostTypeSql, new { Id = hostId }, transaction, cancellationToken: token));
        return type == EnumText.Of(AssetType.PhysicalServer);
    }

    private static object Parameters(AssetFields f, DateTimeOffset now) => new
    {
        AssetTag = f.AssetTag.Trim(),
        SerialNumber = Clean(f.SerialNumber),
        Manufacturer = Clean(f.Manufacturer),
        Model = Clean(f.Model),
        f.PurchaseDate,
        f.WarrantyEnd,
        Environment = EnumText.Of(f.Environment),
        f.CpuCores,
        f.HostAssetId,
        Notes = Clean(f.Notes),
        Now = now,
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
