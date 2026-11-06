using Dapper;
using Deckard.Core.Assets;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// Asset movements. Each runs in one transaction that starts by locking the asset row (UPDLOCK), which
/// serializes concurrent writes on the same asset (research R4). History is append-only: the only
/// UPDATE on asset_assignment fills the end of the open assignment.
/// </summary>
public sealed class AssetMovements(Db db, TimeProvider time)
{
    public const string PersonNotFound = "Pessoa não encontrada.";

    private const string LockAssetSql = "SELECT id, status FROM asset WITH (UPDLOCK, ROWLOCK) WHERE id = @Id";

    private const string OpenAssignmentSql = """
        SELECT id, person_id, start_date FROM asset_assignment WHERE asset_id = @AssetId AND end_date IS NULL
        """;

    // Locked last, after the asset (research R6); offboarded people receive no asset (FR-030).
    private const string PersonSql = $"""
        SELECT p.id, p.is_active, {AccessGrants.IsOffboardedSql} AS is_offboarded
        FROM person p WITH (UPDLOCK, ROWLOCK) WHERE p.id = @Id
        """;

    // Half-open periods; open = '9999-12-31'; empty periods (corrections) never overlap.
    private const string OverlapSql = """
        SELECT COUNT(*) FROM asset_assignment
        WHERE asset_id = @AssetId
          AND start_date < @End
          AND @Start < COALESCE(end_date, '9999-12-31')
          AND (end_date IS NULL OR end_date > start_date)
        """;

    private const string CloseSql = """
        UPDATE asset_assignment
        SET end_date = @EndDate, end_reason = @EndReason, closed_by = @User, closed_at = @Now,
            note = COALESCE(@Note, note)
        WHERE id = @Id AND end_date IS NULL
        """;

    private const string OpenSql = """
        INSERT INTO asset_assignment (asset_id, person_id, start_date, note, created_by, created_at)
        VALUES (@AssetId, @PersonId, @StartDate, @Note, @User, @Now)
        """;

    private const string InsertPastSql = """
        INSERT INTO asset_assignment (asset_id, person_id, start_date, end_date, end_reason, note, created_by, created_at, closed_by, closed_at)
        VALUES (@AssetId, @PersonId, @StartDate, @EndDate, 'retroactive', @Note, @User, @Now, @User, @Now)
        """;

    private const string UpdateStatusSql = "UPDATE asset SET status = @Status, updated_at = @Now WHERE id = @Id";

    private const string InsertStatusChangeSql = """
        INSERT INTO asset_status_change (asset_id, from_status, to_status, effective_date, note, created_by, created_at)
        VALUES (@AssetId, @FromStatus, @ToStatus, @EffectiveDate, @Note, @User, @Now)
        """;

    private static readonly DateOnly OpenEnd = new(9999, 12, 31);

    public Task<WriteResult> AssignAsync(long assetId, long personId, DateOnly date, string? note, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, async (ctx) =>
        {
            var person = await ctx.PersonAsync(personId);
            if (person is null) return WriteResult.Conflict(PersonNotFound);
            var decision = AssetRules.Assign(ctx.Status, ctx.Open?.PersonId, person.IsActive, person.IsOffboarded);
            return await ctx.ApplyAsync(decision, date, personId, note, user);
        });

    public Task<WriteResult> TransferAsync(long assetId, long personId, DateOnly date, string? note, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, async (ctx) =>
        {
            var person = await ctx.PersonAsync(personId);
            if (person is null) return WriteResult.Conflict(PersonNotFound);
            var decision = AssetRules.Transfer(ctx.Status, ctx.Open?.PersonId, personId, person.IsActive, person.IsOffboarded);
            return await ctx.ApplyAsync(decision, date, personId, note, user);
        });

    public Task<WriteResult> ReturnAsync(long assetId, AssetStatus target, DateOnly date, string? note, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, ctx => ctx.ApplyAsync(AssetRules.Return(ctx.Open?.PersonId, target), date, null, note, user));

    public Task<WriteResult> ChangeStatusAsync(long assetId, AssetStatus target, DateOnly date, string? note, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, ctx => ctx.ApplyAsync(AssetRules.ChangeStatus(ctx.Status, ctx.Open?.PersonId, target), date, null, note, user));

    public Task<WriteResult> CorrectAsync(long assetId, string note, DateOnly today, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, ctx => ctx.ApplyAsync(AssetRules.Correct(ctx.Open?.PersonId), today, null, note, user));

    public Task<WriteResult> AddPastAssignmentAsync(
        long assetId, long personId, DateOnly start, DateOnly end, string? note, DateOnly today, string user, CancellationToken ct) =>
        RunAsync(assetId, ct, async (ctx) =>
        {
            if (await ctx.PersonAsync(personId) is null) return WriteResult.Conflict(PersonNotFound);
            if (PeriodRules.CheckPastPeriod(start, end, today) is { } refusal) return WriteResult.Conflict(refusal);
            if (await ctx.OverlapsAsync(start, end)) return WriteResult.Conflict(PeriodRules.Overlap);

            await ctx.ExecuteAsync(InsertPastSql, new { AssetId = assetId, PersonId = personId, StartDate = start, EndDate = end, Note = note, User = user, ctx.Now });
            return WriteResult.Ok(assetId);
        });

    private Task<WriteResult> RunAsync(long assetId, CancellationToken cancellationToken, Func<MovementContext, Task<WriteResult>> operation) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var context = new MovementContext(connection, transaction, token, assetId, time.GetUtcNow());
            var asset = await context.QuerySingleOrDefaultAsync<LockedAsset>(LockAssetSql, new { Id = assetId });
            if (asset is null) return WriteResult.NotFound;

            context.Status = EnumText.Parse<AssetStatus>(asset.Status);
            context.Open = await context.QuerySingleOrDefaultAsync<OpenAssignment>(OpenAssignmentSql, new { AssetId = assetId });

            return await operation(context);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    private sealed class LockedAsset
    {
        public long Id { get; init; }
        public string Status { get; init; } = "";
    }

    private sealed class OpenAssignment
    {
        public long Id { get; init; }
        public long PersonId { get; init; }
        public DateOnly StartDate { get; init; }
    }

    private sealed class PersonState
    {
        public long Id { get; init; }
        public bool IsActive { get; init; }
        public bool IsOffboarded { get; init; }
    }

    private sealed class MovementContext(SqlConnection connection, SqlTransaction transaction, CancellationToken token, long assetId, DateTimeOffset now)
    {
        public DateTimeOffset Now { get; } = now;
        public AssetStatus Status { get; set; }
        public OpenAssignment? Open { get; set; }

        public Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object parameters) =>
            connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, parameters, transaction, cancellationToken: token));

        public Task<int> ExecuteAsync(string sql, object parameters) =>
            connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: token));

        public Task<PersonState?> PersonAsync(long personId) => QuerySingleOrDefaultAsync<PersonState>(PersonSql, new { Id = personId });

        public async Task<bool> OverlapsAsync(DateOnly start, DateOnly? end) =>
            await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                OverlapSql,
                new { AssetId = assetId, Start = start, End = end ?? OpenEnd },
                transaction,
                cancellationToken: token)) > 0;

        public async Task<WriteResult> ApplyAsync(AssetDecision decision, DateOnly date, long? newPersonId, string? note, string user)
        {
            if (!decision.Allowed) return WriteResult.Conflict(decision.Refusal!);

            if (decision.CloseReason is { } reason && Open is not null)
            {
                // A correction leaves an empty period [start, start): the assignment never happened.
                var endDate = reason == AssignmentEndReason.Correction ? Open.StartDate : date;
                if (PeriodRules.CheckClose(endDate, Open.StartDate) is { } refusal) return WriteResult.Conflict(refusal);

                await ExecuteAsync(CloseSql, new { Id = Open.Id, EndDate = endDate, EndReason = EnumText.Of(reason), User = user, Now, Note = note });
            }

            if (decision.OpensAssignment)
            {
                if (await OverlapsAsync(date, null)) return WriteResult.Conflict(PeriodRules.Overlap);
                await ExecuteAsync(OpenSql, new { AssetId = assetId, PersonId = newPersonId, StartDate = date, Note = note, User = user, Now });
            }

            if (decision.NewStatus != Status)
            {
                // Retired or lost: its license grants end in this same transaction (feature 003, research R7).
                if (decision.NewStatus is AssetStatus.Retired or AssetStatus.Lost)
                {
                    await LicenseGrants.CloseForAssetAsync(connection, transaction, assetId, decision.NewStatus, date, user, Now, token);
                }

                await ExecuteAsync(UpdateStatusSql, new { Id = assetId, Status = EnumText.Of(decision.NewStatus), Now });
                await ExecuteAsync(InsertStatusChangeSql, new
                {
                    AssetId = assetId,
                    FromStatus = EnumText.Of(Status),
                    ToStatus = EnumText.Of(decision.NewStatus),
                    EffectiveDate = date,
                    Note = note,
                    User = user,
                    Now,
                });
            }

            return WriteResult.Ok(assetId);
        }
    }
}
