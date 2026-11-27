using Deckard.Infrastructure.Graph;
using Deckard.Infrastructure.Notifications;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Deckard.Infrastructure.Jobs;

/// <summary>What the scheduler needs from the routine; replaced by a fake in the scheduler tests.</summary>
internal interface IDailyRoutineRunner
{
    Task<bool> TryRunAsync(string origin, CancellationToken cancellationToken);
}

/// <summary>In-memory state of the current run (research R3). Not persisted: a restart resets it.</summary>
public sealed record RoutineState(bool Running, DateTimeOffset? StartedAt, string? Origin)
{
    public static readonly RoutineState Idle = new(false, null, null);
}

/// <summary>
/// The daily routine (research R3): Entra sync, then the risk evaluation. The evaluation always runs,
/// whatever happened to the sync (FR-003). One run at a time in the process; the sync and the
/// alert reconciliation also hold their own database application locks.
/// </summary>
public sealed class DailyRoutine(
    EntraSyncService sync,
    AlertEvaluator evaluator,
    TimeProvider time,
    IHostApplicationLifetime lifetime,
    ILogger<DailyRoutine> logger) : IDailyRoutineRunner
{
    /// <summary>Recorded as the sync run's triggered_by for the scheduled run (FR-006).</summary>
    public const string SchedulerOrigin = "scheduler";

    private readonly SemaphoreSlim gate = new(1, 1);
    private volatile RoutineState state = RoutineState.Idle;

    public RoutineState Status => state;

    /// <summary>Runs the routine and waits for it; false when another run is in progress.</summary>
    public async Task<bool> TryRunAsync(string origin, CancellationToken cancellationToken)
    {
        if (!TryEnter(origin))
        {
            return false;
        }

        try
        {
            await RunAsync(origin, cancellationToken);
        }
        finally
        {
            Exit();
        }

        return true;
    }

    /// <summary>
    /// Starts the routine in the background (manual trigger, 202) and returns when it started; null when
    /// another run is in progress.
    /// </summary>
    public DateTimeOffset? TryStart(string origin)
    {
        if (!TryEnter(origin))
        {
            return null;
        }

        var startedAt = state.StartedAt;

        _ = Task.Run(async () =>
        {
            try
            {
                await RunAsync(origin, lifetime.ApplicationStopping);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Daily routine started by {Origin} failed", origin);
            }
            finally
            {
                Exit();
            }
        });
        return startedAt;
    }

    private bool TryEnter(string origin)
    {
        if (!gate.Wait(0))
        {
            return false;
        }

        state = new RoutineState(true, time.GetUtcNow(), origin);
        return true;
    }

    private void Exit()
    {
        state = RoutineState.Idle;
        gate.Release();
    }

    private async Task RunAsync(string origin, CancellationToken cancellationToken)
    {
        logger.LogInformation("Daily routine started by {Origin}", origin);
        try
        {
            var result = await sync.RunAsync(origin, cancellationToken);
            logger.LogInformation("Daily routine sync step by {Origin}: {Outcome}", origin, result.Outcome);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // EntraSyncService records its own failures; this only covers the run record itself failing.
            logger.LogError(exception, "Daily routine sync step by {Origin} failed", origin);
        }

        var evaluation = await evaluator.EvaluateAsync(cancellationToken);
        logger.LogInformation(
            "Daily routine by {Origin} finished: {Succeeded} rules evaluated, {Failed} failed",
            origin, evaluation.Succeeded.Count, evaluation.Failed.Count);
    }
}
