using Deckard.Core.Alerts;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Deckard.IntegrationTests.Alerts;

/// <summary>The evaluation loop and the reconciliation against the real schema (research R5, FR-003, FR-019 to FR-021).</summary>
public sealed class AlertEvaluatorTests(SqlServerFixture database) : IntegrationTest(database)
{
    private AlertEvaluator Evaluator => Api.Services.GetRequiredService<AlertEvaluator>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A rule that always detects what the test currently puts in <paramref name="detect"/>.</summary>
    private static AlertRuleDefinition Rule(AlertRule rule, Func<IReadOnlyList<DetectedAlert>> detect) =>
        new(rule, (_, _, _) => Task.FromResult(detect()));

    private static DetectedAlert Over(long licenseId, int excess = 1) =>
        DetectedAlert.Create(AlertRule.OverAllocated, AlertSeverity.Warning, AlertEntity.License(licenseId), new { excess }, licenseId: licenseId);

    private sealed record AlertRow(long Id, string Payload, DateTimeOffset LastSeenAt, DateTimeOffset? ClosedAt, string? CloseReason, long? PersonId);

    private Task<IReadOnlyList<AlertRow>> AlertsAsync() =>
        Data.QueryAsync<AlertRow>("SELECT id, payload, last_seen_at, closed_at, close_reason, person_id FROM alert ORDER BY id");

    [Fact]
    public async Task Repeated_evaluations_keep_one_alert_and_refresh_it()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var excess = 1;
        var rule = Rule(AlertRule.OverAllocated, () => [Over(licenseId, excess)]);

        await Evaluator.EvaluateAsync([rule], Ct);
        var first = (await AlertsAsync()).ShouldHaveSingleItem();

        excess = 2;
        for (var i = 0; i < 10; i++)
        {
            Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(1);
            await Evaluator.EvaluateAsync([rule], Ct);
        }

        var alert = (await AlertsAsync()).ShouldHaveSingleItem();
        alert.Id.ShouldBe(first.Id);
        alert.ClosedAt.ShouldBeNull();
        alert.Payload.ShouldContain("\"excess\":2");
        alert.LastSeenAt.ShouldBeGreaterThan(first.LastSeenAt);
    }

    [Fact]
    public async Task A_condition_that_ends_closes_the_alert_and_its_return_opens_a_new_one()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var present = true;
        var rule = Rule(AlertRule.OverAllocated, () => present ? [Over(licenseId)] : []);

        await Evaluator.EvaluateAsync([rule], Ct);
        present = false;
        await Evaluator.EvaluateAsync([rule], Ct);
        present = true;
        await Evaluator.EvaluateAsync([rule], Ct);

        var alerts = await AlertsAsync();
        alerts.Count.ShouldBe(2);
        alerts[0].CloseReason.ShouldBe("resolved");
        alerts[1].ClosedAt.ShouldBeNull();
    }

    [Fact]
    public async Task A_refresh_keeps_read_marks()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var rule = Rule(AlertRule.OverAllocated, () => [Over(licenseId)]);
        await Evaluator.EvaluateAsync([rule], Ct);
        var alertId = (await AlertsAsync()).Single().Id;
        await Data.ScalarAsync<int>(
            "INSERT INTO alert_read (alert_id, username, read_at) VALUES (@Id, N'admin@spin', SYSDATETIMEOFFSET()); SELECT 1", new { Id = alertId });

        await Evaluator.EvaluateAsync([rule], Ct);

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert_read WHERE alert_id = @Id", new { Id = alertId })).ShouldBe(1);
        (await AlertsAsync()).ShouldHaveSingleItem().Id.ShouldBe(alertId);
    }

    [Fact]
    public async Task A_refresh_rewrites_the_references()
    {
        var licenseId = await Data.LicenseAsync("Visual Studio");
        var holderA = await Data.EntraPersonAsync("Ana", accountEnabled: false);
        var holderB = await Data.EntraPersonAsync("Bruno", accountEnabled: false);
        var holder = holderA;
        var rule = Rule(AlertRule.HolderInactive, () =>
        [
            DetectedAlert.Create(AlertRule.HolderInactive, AlertSeverity.Warning, AlertEntity.License(licenseId), new { }, licenseId: licenseId, personId: holder),
        ]);

        await Evaluator.EvaluateAsync([rule], Ct);
        holder = holderB;
        await Evaluator.EvaluateAsync([rule], Ct);

        (await AlertsAsync()).ShouldHaveSingleItem().PersonId.ShouldBe(holderB);
    }

    [Fact]
    public async Task A_failing_rule_leaves_its_alerts_alone_and_the_others_still_run()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var failingOpen = await Data.AlertAsync("sync_failed", "warning", "sync_failed:system:-");
        var failing = new AlertRuleDefinition(AlertRule.SyncFailed, (_, _, _) => throw new InvalidOperationException("boom"));
        var working = Rule(AlertRule.OverAllocated, () => [Over(licenseId)]);

        var result = await Evaluator.EvaluateAsync([failing, working], Ct);

        result.Failed.ShouldBe([AlertRule.SyncFailed]);
        result.Succeeded.ShouldBe([AlertRule.OverAllocated]);
        var alerts = await AlertsAsync();
        alerts.Count.ShouldBe(2);
        alerts.Single(a => a.Id == failingOpen).ClosedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Concurrent_evaluations_open_the_alert_once()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var rule = Rule(AlertRule.OverAllocated, () => [Over(licenseId)]);

        await Task.WhenAll(Evaluator.EvaluateAsync([rule], Ct), Evaluator.EvaluateAsync([rule], Ct));

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert WHERE closed_at IS NULL")).ShouldBe(1);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert")).ShouldBe(1);
    }
}
