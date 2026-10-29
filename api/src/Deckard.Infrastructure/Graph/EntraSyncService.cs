using Dapper;
using Deckard.Core.Sync;
using Deckard.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace Deckard.Infrastructure.Graph;

public enum SyncOutcome
{
    Succeeded,
    Failed,
    AlreadyRunning,
}

public sealed record SyncResult(SyncOutcome Outcome, SyncRunRow? Run);

/// <summary>
/// Manual Entra ID sync (US5). Reads Entra outside the transaction, then plans and applies all changes in
/// one transaction guarded by an application lock. Every run, succeeded or failed, is recorded in
/// sync_run outside the data transaction, so a failure is kept even though no person changed (FR-011).
/// </summary>
public sealed class EntraSyncService(
    IEntraDirectoryReader directory,
    Db db,
    SyncRunStore runs,
    TimeProvider time,
    ILogger<EntraSyncService> logger)
{
    private const string AppLockSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'deckard:entra-sync', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0;
        SELECT @result;
        """;

    public async Task<SyncResult> RunAsync(string triggeredBy, CancellationToken cancellationToken)
    {
        var startedAt = time.GetUtcNow();
        SyncPlan? plan;
        try
        {
            var users = await directory.ListMemberUsersAsync(cancellationToken);
            plan = await db.InTransactionAsync<SyncPlan?>(async (connection, transaction, token) =>
            {
                var granted = await connection.ExecuteScalarAsync<int>(new CommandDefinition(AppLockSql, transaction: transaction, cancellationToken: token));
                if (granted < 0)
                {
                    return null;
                }

                var people = await PersonStore.ListForSyncAsync(connection, transaction, token);
                var computed = EntraSyncPlanner.Plan(people, users);
                await PersonStore.ApplySyncPlanAsync(computed, time.GetUtcNow(), connection, transaction, token);
                return computed;
            }, cancellationToken, commitWhen: result => result is not null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Entra ID sync triggered by {TriggeredBy} failed", triggeredBy);
            var failed = await runs.InsertAsync(
                new NewSyncRun(startedAt, time.GetUtcNow(), triggeredBy, SyncStatus.Failed, 0, 0, 0, exception.Message),
                CancellationToken.None);
            return new SyncResult(SyncOutcome.Failed, failed);
        }

        if (plan is null)
        {
            return new SyncResult(SyncOutcome.AlreadyRunning, null);
        }

        var run = await runs.InsertAsync(
            new NewSyncRun(startedAt, time.GetUtcNow(), triggeredBy, SyncStatus.Succeeded, plan.CreatedCount, plan.UpdatedCount, plan.DisabledCount, null),
            cancellationToken);
        logger.LogInformation(
            "Entra ID sync by {TriggeredBy}: {Created} created, {Updated} updated, {Disabled} disabled",
            triggeredBy, plan.CreatedCount, plan.UpdatedCount, plan.DisabledCount);
        return new SyncResult(SyncOutcome.Succeeded, run);
    }
}
