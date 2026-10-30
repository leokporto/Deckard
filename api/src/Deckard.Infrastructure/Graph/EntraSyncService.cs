using Dapper;
using Deckard.Core.Sync;
using Deckard.Core.Time;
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
/// one transaction guarded by an application lock: people first, then the Microsoft 365 licenses and
/// grants (feature 003, research R8), so a failure leaves neither partially changed. Every run, succeeded
/// or failed, is recorded in sync_run outside the data transaction, so a failure is kept even though no
/// data changed (FR-011).
/// </summary>
public sealed class EntraSyncService(
    IEntraDirectoryReader directory,
    Db db,
    SyncRunStore runs,
    TimeProvider time,
    BusinessCalendar calendar,
    ILogger<EntraSyncService> logger)
{
    private const string AppLockSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'deckard:entra-sync', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0;
        SELECT @result;
        """;

    private sealed record AppliedPlans(SyncPlan People, M365SyncPlan Licenses);

    public async Task<SyncResult> RunAsync(string triggeredBy, CancellationToken cancellationToken)
    {
        var startedAt = time.GetUtcNow();
        AppliedPlans? plan;
        try
        {
            var users = await directory.ListMemberUsersAsync(cancellationToken);
            var skus = await directory.ListSubscribedSkusAsync(cancellationToken);
            plan = await db.InTransactionAsync<AppliedPlans?>(async (connection, transaction, token) =>
            {
                var granted = await connection.ExecuteScalarAsync<int>(new CommandDefinition(AppLockSql, transaction: transaction, cancellationToken: token));
                if (granted < 0)
                {
                    return null;
                }

                var now = time.GetUtcNow();
                var people = await PersonStore.ListForSyncAsync(connection, transaction, token);
                var peoplePlan = EntraSyncPlanner.Plan(people, users);
                await PersonStore.ApplySyncPlanAsync(peoplePlan, now, connection, transaction, token);

                // Read after the people plan, so people created in this run receive their grants.
                var state = await LicenseStore.ListForSyncAsync(connection, transaction, token);
                var today = calendar.Today;
                var licensePlan = M365SyncPlanner.Plan(skus, users, state.Licenses, state.OpenGrants, state.PersonIdByObjectId, today);
                await LicenseStore.ApplyM365PlanAsync(licensePlan, state, today, triggeredBy, now, connection, transaction, token);

                return new AppliedPlans(peoplePlan, licensePlan);
            }, cancellationToken, commitWhen: result => result is not null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Entra ID sync triggered by {TriggeredBy} failed", triggeredBy);
            var failed = await runs.InsertAsync(
                new NewSyncRun(startedAt, time.GetUtcNow(), triggeredBy, SyncStatus.Failed, 0, 0, 0, 0, 0, 0, 0, 0, exception.Message),
                CancellationToken.None);
            return new SyncResult(SyncOutcome.Failed, failed);
        }

        if (plan is null)
        {
            return new SyncResult(SyncOutcome.AlreadyRunning, null);
        }

        var (p, l) = (plan.People, plan.Licenses);
        var run = await runs.InsertAsync(
            new NewSyncRun(startedAt, time.GetUtcNow(), triggeredBy, SyncStatus.Succeeded, p.CreatedCount, p.UpdatedCount, p.DisabledCount,
                l.LicensesCreated, l.LicensesUpdated, l.LicensesDeactivated, l.GrantsOpened, l.GrantsClosed, null),
            cancellationToken);
        logger.LogInformation(
            "Entra ID sync by {TriggeredBy}: {Created} created, {Updated} updated, {Disabled} disabled; licenses {LicensesCreated} created, "
                + "{LicensesUpdated} updated, {LicensesDeactivated} deactivated; grants {GrantsOpened} opened, {GrantsClosed} closed",
            triggeredBy, p.CreatedCount, p.UpdatedCount, p.DisabledCount,
            l.LicensesCreated, l.LicensesUpdated, l.LicensesDeactivated, l.GrantsOpened, l.GrantsClosed);
        return new SyncResult(SyncOutcome.Succeeded, run);
    }
}
