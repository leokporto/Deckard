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
    string? ErrorMessage);

public sealed class SyncRunStore(Db db)
{
    private const string SelectRun = """
        SELECT {0} id, started_at, finished_at, triggered_by, status AS status_text, created_count, updated_count,
               disabled_count, error_message
        FROM sync_run
        """;

    private const string InsertSql = """
        INSERT INTO sync_run (started_at, finished_at, triggered_by, status, created_count, updated_count, disabled_count, error_message)
        OUTPUT INSERTED.id
        VALUES (@StartedAt, @FinishedAt, @TriggeredBy, @Status, @CreatedCount, @UpdatedCount, @DisabledCount, @ErrorMessage)
        """;

    private static readonly string GetSql = string.Format(SelectRun, "") + " WHERE id = @Id";
    private static readonly string LastSql = string.Format(SelectRun, "TOP (1)") + " ORDER BY started_at DESC, id DESC";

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
                run.ErrorMessage,
            }, transaction, cancellationToken: token));
            return await connection.QuerySingleAsync<SyncRunRow>(new CommandDefinition(GetSql, new { Id = id }, transaction, cancellationToken: token));
        }, cancellationToken);

    public Task<SyncRunRow?> GetLastAsync(CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<SyncRunRow>(new CommandDefinition(LastSql, cancellationToken: token)),
            cancellationToken);
}
