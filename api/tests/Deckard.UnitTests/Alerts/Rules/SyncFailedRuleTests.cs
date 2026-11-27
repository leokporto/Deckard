using Deckard.Core.Alerts;
using Deckard.Core.Alerts.Rules;
using Shouldly;

namespace Deckard.UnitTests.Alerts.Rules;

public class SyncFailedRuleTests
{
    private static readonly DateTimeOffset StartedAt = new(2026, 3, 15, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_failed_last_run_is_a_warning_about_the_system()
    {
        var alert = SyncFailedRule.Detect(new LastSyncRun(3, StartedAt, Failed: true, "Graph indisponível")).ShouldHaveSingleItem();

        alert.Rule.ShouldBe(AlertRule.SyncFailed);
        alert.Severity.ShouldBe(AlertSeverity.Warning);
        alert.Key.ShouldBe("sync_failed:system:-");
        alert.Payload.ShouldBe(new SyncFailedPayload(3, StartedAt, "Graph indisponível"));
        alert.LicenseId.ShouldBeNull();
        alert.PersonId.ShouldBeNull();
    }

    [Fact]
    public void A_successful_last_run_is_no_alert() =>
        SyncFailedRule.Detect(new LastSyncRun(4, StartedAt, Failed: false, null)).ShouldBeEmpty();

    [Fact]
    public void No_run_yet_is_no_alert() => SyncFailedRule.Detect(null).ShouldBeEmpty();
}
