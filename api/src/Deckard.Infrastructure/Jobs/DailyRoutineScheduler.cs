using Deckard.Core.Alerts;
using Deckard.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deckard.Infrastructure.Jobs;

/// <summary>
/// Runs the daily routine at <see cref="RoutineOptions.DailyAt"/> São Paulo time (research R1). A one-minute
/// PeriodicTimer on the injected TimeProvider checks whether the next occurrence is due; there is no
/// catch-up after downtime and a run refused because another is in progress is not retried.
/// </summary>
internal sealed class DailyRoutineScheduler(
    IDailyRoutineRunner routine,
    IOptions<RoutineOptions> options,
    TimeProvider time,
    ILogger<DailyRoutineScheduler> logger) : BackgroundService
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.SchedulerEnabled)
        {
            logger.LogInformation("Daily routine scheduler is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        var next = RoutineSchedule.NextOccurrence(time.GetUtcNow(), settings.DailyAt, SaoPaulo);
        logger.LogInformation("Daily routine scheduled for {Next}", next);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var now = time.GetUtcNow();
                if (now < next)
                {
                    continue;
                }

                try
                {
                    if (!await routine.TryRunAsync(DailyRoutine.SchedulerOrigin, stoppingToken))
                    {
                        logger.LogWarning("Scheduled daily routine skipped: another run is in progress");
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // Caught so the host stays up: an exception escaping a BackgroundService stops the
                    // whole application (.NET 8+). The failure is logged, never silenced (plan, note 1).
                    logger.LogError(exception, "Scheduled daily routine failed");
                }

                next = RoutineSchedule.NextOccurrence(time.GetUtcNow(), settings.DailyAt, SaoPaulo);
                logger.LogInformation("Daily routine scheduled for {Next}", next);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutting down.
        }
    }
}
