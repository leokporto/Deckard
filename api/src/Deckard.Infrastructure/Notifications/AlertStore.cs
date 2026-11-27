using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Dapper;
using Deckard.Core.Alerts;
using Deckard.Infrastructure.Data;

namespace Deckard.Infrastructure.Notifications;

public sealed record ReconcileCounts(int Inserted, int Refreshed, int Closed);

/// <summary>Filters of the alert list (contract "Avisos"); null means "any".</summary>
public sealed record AlertFilter(
    bool Closed = false,
    AlertSeverity? Severity = null,
    AlertRule? Rule = null,
    bool? Read = null,
    long? LicenseId = null,
    long? PersonId = null,
    long? AssetId = null);

public enum MarkReadOutcome
{
    Marked,
    NotFound,
    Closed,
}

public sealed class AlertRow
{
    public long Id { get; init; }
    public string RuleText { get; init; } = "";
    public AlertRule Rule => EnumText.Parse<AlertRule>(RuleText);
    public string SeverityText { get; init; } = "";
    public AlertSeverity Severity => EnumText.Parse<AlertSeverity>(SeverityText);
    public int? Band { get; init; }
    public DateOnly? TargetDate { get; init; }
    public long? LicenseId { get; init; }
    public long? PersonId { get; init; }
    public long? AssetId { get; init; }
    public string Payload { get; init; } = "{}";
    public DateTimeOffset OpenedAt { get; init; }
    public DateTimeOffset LastSeenAt { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public string? CloseReasonText { get; init; }
    public AlertCloseReason? CloseReason => EnumText.ParseOrNull<AlertCloseReason>(CloseReasonText);
    public bool IsRead { get; init; }
}

/// <summary>
/// Persists alerts. The reconciliation of one rule runs in one transaction under the alerts application
/// lock, so concurrent evaluations never open the same key twice (research R4, R5).
/// </summary>
public sealed class AlertStore(Db db)
{
    /// <summary>
    /// camelCase payloads with snake_case enums, the same JSON the API returns. Accented names stay readable
    /// in the database instead of \u escapes; the payload is never embedded in HTML.
    /// </summary>
    public static readonly JsonSerializerOptions PayloadJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private const string AppLockSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'deckard:alerts', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
        SELECT @result;
        """;

    private const string OpenOfRuleSql = """
        SELECT id, [rule] AS rule_text, dedup_key, band, target_date
        FROM alert
        WHERE [rule] = @Rule AND closed_at IS NULL
        """;

    private const string InsertSql = """
        INSERT INTO alert ([rule], severity, dedup_key, band, target_date, license_id, person_id, asset_id, payload, opened_at, last_seen_at)
        VALUES (@Rule, @Severity, @DedupKey, @Band, @TargetDate, @LicenseId, @PersonId, @AssetId, @Payload, @Now, @Now)
        """;

    // References are rewritten too: they can change while the key stays (research R5).
    private const string RefreshSql = """
        UPDATE alert
        SET payload = @Payload, license_id = @LicenseId, person_id = @PersonId, asset_id = @AssetId, last_seen_at = @Now
        WHERE id = @Id AND closed_at IS NULL
        """;

    private const string CloseSql = """
        UPDATE alert
        SET closed_at = @Now, close_reason = @Reason
        WHERE id = @Id AND closed_at IS NULL
        """;

    // Read marks belong to each Admin (research R8); "read" is the caller's own mark.
    private const string SelectAlert = """
        SELECT {0} a.id, a.[rule] AS rule_text, a.severity AS severity_text, a.band, a.target_date, a.license_id, a.person_id,
               a.asset_id, a.payload, a.opened_at, a.last_seen_at, a.closed_at, a.close_reason AS close_reason_text,
               CAST(CASE WHEN r.alert_id IS NULL THEN 0 ELSE 1 END AS bit) AS is_read
        FROM alert a
        LEFT JOIN alert_read r ON r.alert_id = a.id AND r.username = @Username
        WHERE {1}
          AND (@Severity IS NULL OR a.severity = @Severity)
          AND (@Rule IS NULL OR a.[rule] = @Rule)
          AND (@Read IS NULL OR (@Read = 1 AND r.alert_id IS NOT NULL) OR (@Read = 0 AND r.alert_id IS NULL))
          AND (@LicenseId IS NULL OR a.license_id = @LicenseId)
          AND (@PersonId IS NULL OR a.person_id = @PersonId)
          AND (@AssetId IS NULL OR a.asset_id = @AssetId)
        """;

    private static readonly string ListOpenSql = string.Format(SelectAlert, "", "a.closed_at IS NULL")
        + " ORDER BY CASE a.severity WHEN 'critical' THEN 0 WHEN 'warning' THEN 1 ELSE 2 END, a.opened_at DESC, a.id DESC";

    // No paging (constitution I): the history shows the 200 most recent.
    private static readonly string ListClosedSql = string.Format(SelectAlert, "TOP (200)", "a.closed_at IS NOT NULL")
        + " ORDER BY a.closed_at DESC, a.id DESC";

    private const string CountUnreadSql = """
        SELECT COUNT(*)
        FROM alert a
        WHERE a.closed_at IS NULL
          AND NOT EXISTS (SELECT 1 FROM alert_read r WHERE r.alert_id = a.id AND r.username = @Username)
        """;

    private const string AlertIsOpenSql = """
        SELECT CAST(CASE WHEN closed_at IS NULL THEN 1 ELSE 0 END AS bit) FROM alert WHERE id = @Id
        """;

    private const string MarkReadSql = """
        INSERT INTO alert_read (alert_id, username, read_at)
        SELECT @Id, @Username, @Now
        WHERE NOT EXISTS (SELECT 1 FROM alert_read WHERE alert_id = @Id AND username = @Username)
        """;

    private const string MarkAllReadSql = """
        INSERT INTO alert_read (alert_id, username, read_at)
        SELECT a.id, @Username, @Now
        FROM alert a
        WHERE a.closed_at IS NULL
          AND NOT EXISTS (SELECT 1 FROM alert_read r WHERE r.alert_id = a.id AND r.username = @Username)
        """;

    public Task<IReadOnlyList<AlertRow>> ListAsync(AlertFilter filter, string username, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<AlertRow>>(async (connection, token) =>
            (await connection.QueryAsync<AlertRow>(new CommandDefinition(filter.Closed ? ListClosedSql : ListOpenSql, new
            {
                Username = username,
                Severity = EnumText.Of(filter.Severity),
                Rule = EnumText.Of(filter.Rule),
                filter.Read,
                filter.LicenseId,
                filter.PersonId,
                filter.AssetId,
            }, cancellationToken: token))).AsList(),
            cancellationToken);

    public Task<int> CountUnreadAsync(string username, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.ExecuteScalarAsync<int>(new CommandDefinition(CountUnreadSql, new { Username = username }, cancellationToken: token)),
            cancellationToken);

    /// <summary>Marks an open alert as read for the user; marking it again is a no-op (FR-023).</summary>
    public Task<MarkReadOutcome> MarkReadAsync(long id, string username, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var open = await connection.QuerySingleOrDefaultAsync<bool?>(
                new CommandDefinition(AlertIsOpenSql, new { Id = id }, transaction, cancellationToken: token));
            if (open is null)
            {
                return MarkReadOutcome.NotFound;
            }

            if (open == false)
            {
                return MarkReadOutcome.Closed;
            }

            await connection.ExecuteAsync(new CommandDefinition(
                MarkReadSql, new { Id = id, Username = username, Now = now }, transaction, cancellationToken: token));
            return MarkReadOutcome.Marked;
        }, cancellationToken);

    public Task<int> MarkAllReadAsync(string username, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.InTransactionAsync((connection, transaction, token) =>
            connection.ExecuteAsync(new CommandDefinition(
                MarkAllReadSql, new { Username = username, Now = now }, transaction, cancellationToken: token)),
            cancellationToken);

    private sealed class OpenAlertRow
    {
        public long Id { get; init; }
        public string RuleText { get; init; } = "";
        public string DedupKey { get; init; } = "";
        public int? Band { get; init; }
        public DateOnly? TargetDate { get; init; }

        public OpenAlert ToOpenAlert() => new(Id, DedupKey, EnumText.Parse<AlertRule>(RuleText), Band, TargetDate);
    }

    public Task<ReconcileCounts> ReconcileAsync(
        AlertRule rule, IReadOnlyList<DetectedAlert> detected, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var granted = await connection.ExecuteScalarAsync<int>(new CommandDefinition(AppLockSql, transaction: transaction, cancellationToken: token));
            if (granted < 0)
            {
                throw new InvalidOperationException($"Could not acquire the alerts lock to reconcile rule {rule} (result {granted}).");
            }

            var open = (await connection.QueryAsync<OpenAlertRow>(new CommandDefinition(
                    OpenOfRuleSql, new { Rule = EnumText.Of(rule) }, transaction, cancellationToken: token)))
                .Select(r => r.ToOpenAlert())
                .ToList();
            var plan = AlertReconciliation.Plan(open, detected);

            foreach (var alert in plan.Inserts)
            {
                await connection.ExecuteAsync(new CommandDefinition(InsertSql, new
                {
                    Rule = EnumText.Of(alert.Rule),
                    Severity = EnumText.Of(alert.Severity),
                    DedupKey = alert.Key,
                    alert.Band,
                    alert.TargetDate,
                    alert.LicenseId,
                    alert.PersonId,
                    alert.AssetId,
                    Payload = Serialize(alert.Payload),
                    Now = now,
                }, transaction, cancellationToken: token));
            }

            foreach (var refresh in plan.Refreshes)
            {
                await connection.ExecuteAsync(new CommandDefinition(RefreshSql, new
                {
                    Id = refresh.AlertId,
                    Payload = Serialize(refresh.Alert.Payload),
                    refresh.Alert.LicenseId,
                    refresh.Alert.PersonId,
                    refresh.Alert.AssetId,
                    Now = now,
                }, transaction, cancellationToken: token));
            }

            foreach (var close in plan.Closes)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    CloseSql, new { Id = close.AlertId, Reason = EnumText.Of(close.Reason), Now = now }, transaction, cancellationToken: token));
            }

            return new ReconcileCounts(plan.Inserts.Count, plan.Refreshes.Count, plan.Closes.Count);
        }, cancellationToken);

    private static string Serialize(object payload) => JsonSerializer.Serialize(payload, payload.GetType(), PayloadJson);
}
