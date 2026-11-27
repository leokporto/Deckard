using Deckard.Core.Alerts;
using Deckard.Core.Alerts.Rules;
using Deckard.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Deckard.Infrastructure.Notifications;

/// <summary>Registers the risk rules, in evaluation order (research R6).</summary>
public static class AlertRules
{
    public static IServiceCollection Register(IServiceCollection services)
    {
        Add(services, AlertRule.LicenseEnd, async (db, today, ct) =>
            RenewalRules.DetectEnd(await AlertSnapshots.RenewalCandidatesAsync(db, ct), today));
        Add(services, AlertRule.LicenseBilling, async (db, today, ct) =>
            RenewalRules.DetectBilling(await AlertSnapshots.RenewalCandidatesAsync(db, ct), today));
        Add(services, AlertRule.SeatsUnassigned, async (db, today, ct) =>
            SeatsUnassignedRule.Detect(await AlertSnapshots.SeatCandidatesAsync(db, ct), today));
        Add(services, AlertRule.OverAllocated, async (db, _, ct) => OverAllocatedRule.Detect(await AlertSnapshots.OverAllocatedAsync(db, ct)));
        Add(services, AlertRule.HolderInactive, async (db, _, ct) => HolderInactiveRule.Detect(await AlertSnapshots.HoldersAsync(db, ct)));
        Add(services, AlertRule.DevTestInProduction, async (db, _, ct) =>
            DevTestInProductionRule.Detect(await AlertSnapshots.DevTestGrantsAsync(db, ct)));
        Add(services, AlertRule.DisabledAccountWithItems, async (db, _, ct) =>
            DisabledAccountWithItemsRule.Detect(await AlertSnapshots.PeopleWithItemsAsync(db, ct)));
        Add(services, AlertRule.OffboardedWithItems, async (db, _, ct) =>
            OffboardedWithItemsRule.Detect(await AlertSnapshots.PeopleWithItemsAsync(db, ct)));
        Add(services, AlertRule.SyncFailed, async (db, _, ct) => SyncFailedRule.Detect(await AlertSnapshots.LastSyncRunAsync(db, ct)));
        return services;
    }

    private static void Add(
        IServiceCollection services, AlertRule rule, Func<Db, DateOnly, CancellationToken, Task<IReadOnlyList<DetectedAlert>>> detect) =>
        services.AddSingleton(new AlertRuleDefinition(rule, detect));
}
