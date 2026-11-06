using Dapper;
using Deckard.Core.Offboarding;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <param name="Created">False when the person already had an open offboarding, which is returned instead.</param>
public sealed record OpenOffboardingResult(WriteResult Result, bool Created);

/// <summary>
/// Outcome of "Desligar". When refused for pending tasks or items without a task, both lists say what is
/// missing (FR-019) and nothing was changed.
/// </summary>
public sealed record CompletionResult(WriteResult Result, IReadOnlyList<OffboardingTaskRow> PendingTasks, IReadOnlyList<PlannedTask> Missing)
{
    public static CompletionResult Of(WriteResult result) => new(result, [], []);
}

/// <summary>
/// Writes of offboardings and their checklists. Opening, generating, refreshing and resolving never close,
/// change or create any assignment, grant or access (FR-011). Every change to an offboarding starts by
/// locking its row and requires it to be open (FR-026).
/// </summary>
public sealed class Offboardings(Db db, TimeProvider time)
{
    private const string LockPersonSql = $"""
        SELECT p.id, {AccessGrants.IsOffboardedSql} AS is_offboarded
        FROM person p WITH (UPDLOCK, ROWLOCK) WHERE p.id = @Id
        """;

    private const string OpenOffboardingOfPersonSql = "SELECT id FROM offboarding WHERE person_id = @Id AND status = 'open'";

    private const string InsertOffboardingSql = """
        INSERT INTO offboarding (person_id, status, opened_by, opened_at, checklist_generated_at)
        OUTPUT INSERTED.id
        VALUES (@PersonId, 'open', @User, @Now, @Now)
        """;

    private const string InsertTaskSql = """
        INSERT INTO offboarding_task
            (offboarding_id, kind, asset_assignment_id, license_grant_id, access_grant_id, license_id, due_date, status, created_at)
        VALUES (@OffboardingId, @Kind, @AssetAssignmentId, @LicenseGrantId, @AccessGrantId, @LicenseId, @DueDate, 'pending', @Now)
        """;

    private const string LockOffboardingOfTaskSql = """
        SELECT o.id, o.status AS status_text
        FROM offboarding o WITH (UPDLOCK, ROWLOCK)
        WHERE o.id = (SELECT t.offboarding_id FROM offboarding_task t WHERE t.id = @Id)
        """;

    private const string ResolveTaskSql = """
        UPDATE offboarding_task
        SET status = @Status, justification = @Justification, resolved_by = @User, resolved_at = @Now
        WHERE id = @Id
        """;

    private const string ReopenTaskSql = """
        UPDATE offboarding_task SET status = 'pending', justification = NULL, resolved_by = NULL, resolved_at = NULL WHERE id = @Id
        """;

    private const string LockOffboardingSql = """
        SELECT id, person_id, status AS status_text FROM offboarding WITH (UPDLOCK, ROWLOCK) WHERE id = @Id
        """;

    private const string TouchChecklistSql = "UPDATE offboarding SET checklist_generated_at = @Now WHERE id = @Id";

    // Completion, research R5: assets, then licenses, then the person, in id order.
    private const string LockAssetsSql = """
        SELECT a.id FROM asset a WITH (UPDLOCK, ROWLOCK)
        WHERE a.id IN (SELECT aa.asset_id FROM asset_assignment aa WHERE aa.person_id = @PersonId AND aa.end_date IS NULL)
        ORDER BY a.id
        """;

    // The licenses of the open grants and of every reduce_seat task, even when its grant is already closed (FR-022a).
    private const string LockLicensesSql = """
        SELECT l.id FROM license l WITH (UPDLOCK, ROWLOCK)
        WHERE l.id IN (SELECT lg.license_id FROM license_grant lg WHERE lg.person_id = @PersonId AND lg.end_date IS NULL)
           OR l.id IN (SELECT lg.license_id FROM offboarding_task t JOIN license_grant lg ON lg.id = t.license_grant_id
                       WHERE t.offboarding_id = @Id AND t.kind = 'reduce_seat')
        ORDER BY l.id
        """;

    private const string LockPersonOnlySql = "SELECT id FROM person WITH (UPDLOCK, ROWLOCK) WHERE id = @PersonId";

    private const string AssetsBackToStockSql = """
        INSERT INTO asset_status_change (asset_id, from_status, to_status, effective_date, created_by, created_at)
        SELECT a.id, 'in_use', 'in_stock', @Date, @User, @Now
        FROM asset a JOIN asset_assignment aa ON aa.asset_id = a.id
        WHERE aa.person_id = @PersonId AND aa.end_date IS NULL AND a.status = 'in_use';

        UPDATE a SET status = 'in_stock', updated_at = @Now
        FROM asset a JOIN asset_assignment aa ON aa.asset_id = a.id
        WHERE aa.person_id = @PersonId AND aa.end_date IS NULL AND a.status = 'in_use';
        """;

    private const string CloseAssignmentsSql = """
        UPDATE asset_assignment SET end_date = @Date, end_reason = 'offboarding', closed_by = @User, closed_at = @Now
        WHERE person_id = @PersonId AND end_date IS NULL
        """;

    private const string CloseLicenseGrantsSql = """
        UPDATE license_grant SET end_date = @Date, end_reason = 'offboarding', closed_by = @User, closed_at = @Now
        WHERE person_id = @PersonId AND end_date IS NULL
        """;

    // One seat less per reduce_seat task marked done, whatever the state of its grant; never below zero (FR-022a).
    private const string ReduceSeatsSql = """
        UPDATE l
        SET quantity = CASE WHEN l.quantity > r.seats THEN l.quantity - r.seats ELSE 0 END, updated_at = @Now
        FROM license l
        JOIN (SELECT lg.license_id, COUNT(*) AS seats
              FROM offboarding_task t JOIN license_grant lg ON lg.id = t.license_grant_id
              WHERE t.offboarding_id = @Id AND t.kind = 'reduce_seat' AND t.status = 'done'
              GROUP BY lg.license_id) r ON r.license_id = l.id
        WHERE l.source = 'manual' AND l.quantity IS NOT NULL
        """;

    private const string CloseAccessGrantsSql = """
        UPDATE access_grant SET end_date = @Date, end_reason = 'offboarding', closed_by = @User, closed_at = @Now
        WHERE person_id = @PersonId AND end_date IS NULL
        """;

    private const string MarkCompletedSql = """
        UPDATE offboarding SET status = 'completed', effective_date = @Date, closed_by = @User, closed_at = @Now WHERE id = @Id
        """;

    private const string MarkCancelledSql = "UPDATE offboarding SET status = 'cancelled', closed_by = @User, closed_at = @Now WHERE id = @Id";

    private const string CurrentCompletedSql = """
        SELECT id FROM offboarding WHERE person_id = @Id AND status = 'completed' AND reinstated_at IS NULL
        """;

    private const string ReinstateSql = "UPDATE offboarding SET reinstated_by = @User, reinstated_at = @Now WHERE id = @Id";

    /// <summary>Cancels an open offboarding; no link, grant, access nor task changes, and the checklist stays in history (FR-025).</summary>
    public Task<WriteResult> CancelAsync(long offboardingId, string user, CancellationToken cancellationToken) =>
        ChangeOffboardingAsync(offboardingId, cancellationToken, async (connection, transaction, _, token) =>
        {
            await connection.ExecuteAsync(new CommandDefinition(
                MarkCancelledSql, new { Id = offboardingId, User = user, Now = time.GetUtcNow() }, transaction, cancellationToken: token));
            return WriteResult.Ok(offboardingId);
        });

    /// <summary>
    /// "Reativar no Deckard": records author and moment on the completed offboarding and reopens nothing (FR-027).
    /// Never done by the Entra sync (FR-028).
    /// </summary>
    public Task<WriteResult> ReinstateAsync(long personId, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var person = await connection.QuerySingleOrDefaultAsync<LockedPerson>(
                new CommandDefinition(LockPersonSql, new { Id = personId }, transaction, cancellationToken: token));
            if (person is null) return WriteResult.NotFound;
            if (OffboardingRules.CheckReinstate(person.IsOffboarded) is { } refusal) return WriteResult.Conflict(refusal);

            var completed = await connection.QuerySingleAsync<long>(
                new CommandDefinition(CurrentCompletedSql, new { Id = personId }, transaction, cancellationToken: token));
            await connection.ExecuteAsync(new CommandDefinition(
                ReinstateSql, new { Id = completed, User = user, Now = time.GetUtcNow() }, transaction, cancellationToken: token));
            return WriteResult.Ok(personId);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>
    /// "Atualizar checklist": adds tasks for the items granted since the last generation and never changes an
    /// existing task (FR-017).
    /// </summary>
    public Task<WriteResult> RefreshAsync(long offboardingId, CancellationToken cancellationToken) =>
        ChangeOffboardingAsync(offboardingId, cancellationToken, async (connection, transaction, offboarding, token) =>
        {
            var items = await OffboardingStore.LoadOpenItemsAsync(connection, transaction, offboarding.PersonId, token);
            var tasks = await OffboardingStore.LoadTasksAsync(connection, transaction, offboardingId, token);
            var now = time.GetUtcNow();
            await InsertTasksAsync(
                connection, transaction, offboardingId, OffboardingChecklist.MissingTasks(items, tasks.Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList()),
                now, token);
            await connection.ExecuteAsync(new CommandDefinition(TouchChecklistSql, new { Id = offboardingId, Now = now }, transaction, cancellationToken: token));
            return WriteResult.Ok(offboardingId);
        });

    /// <summary>
    /// "Desligar", in a single transaction where everything happens or nothing does (FR-021, research R5). The
    /// check runs after the person row is locked, so an item granted meanwhile can never slip through without a
    /// task. Items already closed are not touched (FR-023).
    /// </summary>
    public Task<CompletionResult> CompleteAsync(long offboardingId, DateOnly effectiveDate, DateOnly today, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            Task<int> Execute(string sql, object parameters) =>
                connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: token));

            var offboarding = await connection.QuerySingleOrDefaultAsync<LockedOffboarding>(
                new CommandDefinition(LockOffboardingSql, new { Id = offboardingId }, transaction, cancellationToken: token));
            if (offboarding is null) return CompletionResult.Of(WriteResult.NotFound);
            if (OffboardingRules.CheckChange(EnumText.Parse<OffboardingStatus>(offboarding.StatusText)) is { } notOpen)
            {
                return CompletionResult.Of(WriteResult.Conflict(notOpen));
            }

            var keys = new { Id = offboardingId, offboarding.PersonId };
            await connection.QueryAsync<long>(new CommandDefinition(LockAssetsSql, keys, transaction, cancellationToken: token));
            await connection.QueryAsync<long>(new CommandDefinition(LockLicensesSql, keys, transaction, cancellationToken: token));
            await connection.QueryAsync<long>(new CommandDefinition(LockPersonOnlySql, keys, transaction, cancellationToken: token));

            var items = await OffboardingStore.LoadOpenItemsAsync(connection, transaction, offboarding.PersonId, token);
            var tasks = await OffboardingStore.LoadTasksAsync(connection, transaction, offboardingId, token);
            var pending = tasks.Where(t => t.Status == OffboardingTaskStatus.Pending).ToList();
            var missing = OffboardingChecklist.MissingTasks(items, tasks.Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList());
            if (pending.Count > 0 || missing.Count > 0)
            {
                return new CompletionResult(WriteResult.Conflict(OffboardingRules.PendingOrMissing), pending, missing);
            }

            var toClose = items.Assignments.Select(a => (a.Start, a.Label))
                .Concat(items.Grants.Select(g => (g.Start, g.Label)))
                .Concat(items.Accesses.Select(a => (a.Start, a.Label)));
            if (OffboardingRules.CheckEffectiveDate(effectiveDate, today, toClose) is { } dateRefusal)
            {
                return CompletionResult.Of(WriteResult.Conflict(dateRefusal));
            }

            var change = new { Id = offboardingId, offboarding.PersonId, Date = effectiveDate, User = user, Now = time.GetUtcNow() };
            await Execute(AssetsBackToStockSql, change);
            await Execute(CloseAssignmentsSql, change);
            await Execute(CloseLicenseGrantsSql, change);
            await Execute(ReduceSeatsSql, change);
            await Execute(CloseAccessGrantsSql, change);
            await Execute(MarkCompletedSql, change);
            return CompletionResult.Of(WriteResult.Ok(offboardingId));
        }, cancellationToken, commitWhen: result => result.Result.Outcome == WriteOutcome.Ok);

    /// <summary>
    /// Opens an offboarding and generates its checklist, or returns the open one (FR-009). The person row is
    /// locked first, so simultaneous requests serialize and only one offboarding is opened.
    /// </summary>
    public Task<OpenOffboardingResult> OpenAsync(long personId, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var person = await connection.QuerySingleOrDefaultAsync<LockedPerson>(
                new CommandDefinition(LockPersonSql, new { Id = personId }, transaction, cancellationToken: token));
            if (person is null) return new OpenOffboardingResult(WriteResult.NotFound, false);
            if (OffboardingRules.CheckOpen(person.IsOffboarded) is { } refusal) return new OpenOffboardingResult(WriteResult.Conflict(refusal), false);

            var existing = await connection.QuerySingleOrDefaultAsync<long?>(
                new CommandDefinition(OpenOffboardingOfPersonSql, new { Id = personId }, transaction, cancellationToken: token));
            if (existing is { } openId) return new OpenOffboardingResult(WriteResult.Ok(openId), false);

            var now = time.GetUtcNow();
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertOffboardingSql, new { PersonId = personId, User = user, Now = now }, transaction, cancellationToken: token));

            var items = await OffboardingStore.LoadOpenItemsAsync(connection, transaction, personId, token);
            await InsertTasksAsync(connection, transaction, id, OffboardingChecklist.MissingTasks(items, []), now, token);
            return new OpenOffboardingResult(WriteResult.Ok(id), true);
        }, cancellationToken, commitWhen: result => result.Result.Outcome == WriteOutcome.Ok);

    /// <summary>Marks a task done or "not applicable"; resolving it again replaces the resolution (author and moment).</summary>
    public Task<WriteResult> ResolveTaskAsync(
        long taskId, OffboardingTaskStatus status, string? justification, string user, CancellationToken cancellationToken) =>
        ChangeTaskAsync(taskId, cancellationToken, async (connection, transaction, token) =>
        {
            if (OffboardingRules.CheckResolve(status, justification) is { } refusal) return WriteResult.Conflict(refusal);

            var keepJustification = status == OffboardingTaskStatus.NotApplicable ? justification!.Trim() : null;
            await connection.ExecuteAsync(new CommandDefinition(
                ResolveTaskSql,
                new { Id = taskId, Status = EnumText.Of(status), Justification = keepJustification, User = user, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(taskId);
        });

    /// <summary>Back to pending, clearing justification, author and moment (FR-015).</summary>
    public Task<WriteResult> ReopenTaskAsync(long taskId, CancellationToken cancellationToken) =>
        ChangeTaskAsync(taskId, cancellationToken, async (connection, transaction, token) =>
        {
            await connection.ExecuteAsync(new CommandDefinition(ReopenTaskSql, new { Id = taskId }, transaction, cancellationToken: token));
            return WriteResult.Ok(taskId);
        });

    private Task<WriteResult> ChangeTaskAsync(
        long taskId, CancellationToken cancellationToken, Func<SqlConnection, SqlTransaction, CancellationToken, Task<WriteResult>> change) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var offboarding = await connection.QuerySingleOrDefaultAsync<LockedOffboarding>(
                new CommandDefinition(LockOffboardingOfTaskSql, new { Id = taskId }, transaction, cancellationToken: token));
            if (offboarding is null) return WriteResult.NotFound;
            if (OffboardingRules.CheckChange(EnumText.Parse<OffboardingStatus>(offboarding.StatusText)) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            return await change(connection, transaction, token);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    private Task<WriteResult> ChangeOffboardingAsync(
        long offboardingId,
        CancellationToken cancellationToken,
        Func<SqlConnection, SqlTransaction, LockedOffboarding, CancellationToken, Task<WriteResult>> change) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var offboarding = await connection.QuerySingleOrDefaultAsync<LockedOffboarding>(
                new CommandDefinition(LockOffboardingSql, new { Id = offboardingId }, transaction, cancellationToken: token));
            if (offboarding is null) return WriteResult.NotFound;
            if (OffboardingRules.CheckChange(EnumText.Parse<OffboardingStatus>(offboarding.StatusText)) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            return await change(connection, transaction, offboarding, token);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    private static async Task InsertTasksAsync(
        SqlConnection connection, SqlTransaction transaction, long offboardingId, IEnumerable<PlannedTask> tasks, DateTimeOffset now,
        CancellationToken token)
    {
        foreach (var task in tasks)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                InsertTaskSql,
                new
                {
                    OffboardingId = offboardingId,
                    Kind = EnumText.Of(task.Kind),
                    AssetAssignmentId = task.Kind == OffboardingTaskKind.CollectAsset ? task.ItemId : (long?)null,
                    LicenseGrantId = task.Kind is OffboardingTaskKind.RemoveLicense or OffboardingTaskKind.ReduceSeat ? task.ItemId : (long?)null,
                    AccessGrantId = task.Kind == OffboardingTaskKind.RevokeAccess ? task.ItemId : (long?)null,
                    LicenseId = task.Kind == OffboardingTaskKind.TransferHolder ? task.ItemId : (long?)null,
                    task.DueDate,
                    Now = now,
                },
                transaction,
                cancellationToken: token));
        }
    }

    private sealed class LockedPerson
    {
        public long Id { get; init; }
        public bool IsOffboarded { get; init; }
    }

    private sealed class LockedOffboarding
    {
        public long Id { get; init; }
        public long PersonId { get; init; }
        public string StatusText { get; init; } = "";
    }
}
