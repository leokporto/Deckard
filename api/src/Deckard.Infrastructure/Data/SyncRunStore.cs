using Dapper;
using Deckard.Core.Sync;

namespace Deckard.Infrastructure.Data;

public sealed class SyncRunRow
{
    public long Id { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset FinishedAt { get; init; }
    public string TriggeredBy { get; init; } = "";
    public string StatusText { get; init; } = "";
    public SyncStatus Status => EnumText.Parse<SyncStatus>(StatusText);
    public int CreatedCount { get; init; }
    public int UpdatedCount { get; init; }
    public int DisabledCount { get; init; }
    public int LicensesCreated { get; init; }
    public int LicensesUpdated { get; init; }
    public int LicensesDeactivated { get; init; }
    public int GrantsOpened { get; init; }
    public int GrantsClosed { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed record NewSyncRun(
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    string TriggeredBy,
    SyncStatus Status,
    int CreatedCount,
    int UpdatedCount,
    int DisabledCount,
    int LicensesCreated,
    int LicensesUpdated,
    int LicensesDeactivated,
    int GrantsOpened,
    int GrantsClosed,
    string? ErrorMessage);

public sealed class SyncRunStore(Db db)
{
    private const string SelectRun = """
        SELECT {0} id, started_at, finished_at, triggered_by, status AS status_text, created_count, updated_count,
               disabled_count, licenses_created, licenses_updated, licenses_deactivated, grants_opened, grants_closed,
               error_message
        FROM sync_run
        """;

    private const string InsertSql = """
        INSERT INTO sync_run (started_at, finished_at, triggered_by, status, created_count, updated_count, disabled_count,
                              licenses_created, licenses_updated, licenses_deactivated, grants_opened, grants_closed, error_message)
        OUTPUT INSERTED.id
        VALUES (@StartedAt, @FinishedAt, @TriggeredBy, @Status, @CreatedCount, @UpdatedCount, @DisabledCount,
                @LicensesCreated, @LicensesUpdated, @LicensesDeactivated, @GrantsOpened, @GrantsClosed, @ErrorMessage)
        """;

    private static readonly string GetSql = string.Format(SelectRun, "") + " WHERE id = @Id";
    private static readonly string LastSql = string.Format(SelectRun, "TOP (1)") + " ORDER BY started_at DESC, id DESC";
    private static readonly string ListSql = string.Format(SelectRun, "TOP (@Limit)") + " ORDER BY started_at DESC, id DESC";

    public Task<SyncRunRow> InsertAsync(NewSyncRun run, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(InsertSql, new
            {
                run.StartedAt,
                run.FinishedAt,
                run.TriggeredBy,
                Status = EnumText.Of(run.Status),
                run.CreatedCount,
                run.UpdatedCount,
                run.DisabledCount,
                run.LicensesCreated,
                run.LicensesUpdated,
                run.LicensesDeactivated,
                run.GrantsOpened,
                run.GrantsClosed,
                run.ErrorMessage,
            }, transaction, cancellationToken: token));
            return await connection.QuerySingleAsync<SyncRunRow>(new CommandDefinition(GetSql, new { Id = id }, transaction, cancellationToken: token));
        }, cancellationToken);

    /// <summary>The most recent runs first (FR-006 of feature 005).</summary>
    public Task<IReadOnlyList<SyncRunRow>> ListAsync(int limit, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<SyncRunRow>>(async (connection, token) =>
            (await connection.QueryAsync<SyncRunRow>(new CommandDefinition(ListSql, new { Limit = limit }, cancellationToken: token))).AsList(),
            cancellationToken);

    public Task<SyncRunRow?> GetLastAsync(CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<SyncRunRow>(new CommandDefinition(LastSql, cancellationToken: token)),
            cancellationToken);
}
