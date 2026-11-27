using Deckard.Core.Alerts;
using Deckard.Core.Time;
using Deckard.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace Deckard.Infrastructure.Notifications;

public sealed record EvaluationResult(IReadOnlyList<AlertRule> Succeeded, IReadOnlyList<AlertRule> Failed);

/// <summary>
/// Evaluates every risk rule, each in its own detection and reconciliation (research R5). A rule that
/// fails is logged and the loop moves on; its open alerts stay as they were, because its reconciliation
/// never ran (FR-003, plan note 1).
/// </summary>
public sealed class AlertEvaluator(
    AlertStore store,
    Db db,
    BusinessCalendar calendar,
    TimeProvider time,
    IEnumerable<AlertRuleDefinition> rules,
    ILogger<AlertEvaluator> logger)
{
    private readonly IReadOnlyList<AlertRuleDefinition> registered = rules.ToList();

    public Task<EvaluationResult> EvaluateAsync(CancellationToken cancellationToken) => EvaluateAsync(registered, cancellationToken);

    public async Task<EvaluationResult> EvaluateAsync(IEnumerable<AlertRuleDefinition> definitions, CancellationToken cancellationToken)
    {
        var today = calendar.Today;
        var succeeded = new List<AlertRule>();
        var failed = new List<AlertRule>();
        foreach (var definition in definitions)
        {
            try
            {
                var detected = await definition.DetectAsync(db, today, cancellationToken);
                var counts = await store.ReconcileAsync(definition.Rule, detected, time.GetUtcNow(), cancellationToken);
                logger.LogInformation(
                    "Alert rule {Rule}: {Inserted} opened, {Refreshed} still open, {Closed} closed",
                    definition.Rule, counts.Inserted, counts.Refreshed, counts.Closed);
                succeeded.Add(definition.Rule);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Alert rule {Rule} failed", definition.Rule);
                failed.Add(definition.Rule);
            }
        }

        return new EvaluationResult(succeeded, failed);
    }
}
