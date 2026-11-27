using Deckard.Core.Alerts;
using Shouldly;

namespace Deckard.UnitTests.Alerts;

public class AlertReconciliationTests
{
    private static readonly DateOnly Jan31 = new(2027, 1, 31);

    private static DetectedAlert Over(long licenseId, int excess = 1) =>
        DetectedAlert.Create(AlertRule.OverAllocated, AlertSeverity.Warning, AlertEntity.License(licenseId), new { excess }, licenseId: licenseId);

    private static DetectedAlert End(long licenseId, int band, DateOnly target) =>
        DetectedAlert.Create(
            AlertRule.LicenseEnd, RenewalBand.Severity(band), AlertEntity.License(licenseId), new { }, band: band, targetDate: target, licenseId: licenseId);

    private static OpenAlert Open(long id, DetectedAlert like) => new(id, like.Key, like.Rule, like.Band, like.TargetDate);

    [Fact]
    public void New_detections_are_inserted()
    {
        var plan = AlertReconciliation.Plan([], [Over(1)]);

        plan.Inserts.ShouldHaveSingleItem().Key.ShouldBe("over_allocated:license/1:-");
        plan.Refreshes.ShouldBeEmpty();
        plan.Closes.ShouldBeEmpty();
    }

    [Fact]
    public void A_detection_with_an_open_alert_refreshes_it()
    {
        var detected = Over(1, excess: 2);

        var plan = AlertReconciliation.Plan([Open(10, Over(1))], [detected]);

        plan.Inserts.ShouldBeEmpty();
        var refresh = plan.Refreshes.ShouldHaveSingleItem();
        refresh.AlertId.ShouldBe(10);
        refresh.Alert.ShouldBe(detected);
        plan.Closes.ShouldBeEmpty();
    }

    [Fact]
    public void An_open_alert_no_longer_detected_is_resolved()
    {
        var plan = AlertReconciliation.Plan([Open(10, Over(1))], []);

        plan.Closes.ShouldHaveSingleItem().ShouldBe(new AlertClose(10, AlertCloseReason.Resolved));
    }

    [Fact]
    public void Moving_to_another_band_with_the_same_date_closes_as_band_changed()
    {
        var plan = AlertReconciliation.Plan([Open(10, End(1, 60, Jan31))], [End(1, 30, Jan31)]);

        plan.Closes.ShouldHaveSingleItem().ShouldBe(new AlertClose(10, AlertCloseReason.BandChanged));
        plan.Inserts.ShouldHaveSingleItem().Key.ShouldBe("license_end:license/1:30@2027-01-31");
    }

    [Fact]
    public void A_new_target_date_closes_as_resolved()
    {
        var plan = AlertReconciliation.Plan([Open(10, End(1, 30, Jan31))], [End(1, 30, new DateOnly(2027, 2, 15))]);

        plan.Closes.ShouldHaveSingleItem().ShouldBe(new AlertClose(10, AlertCloseReason.Resolved));
        plan.Inserts.ShouldHaveSingleItem().Key.ShouldBe("license_end:license/1:30@2027-02-15");
    }

    [Fact]
    public void Another_entity_in_another_band_does_not_count_as_band_change()
    {
        var plan = AlertReconciliation.Plan([Open(10, End(1, 60, Jan31))], [End(2, 30, Jan31)]);

        plan.Closes.ShouldHaveSingleItem().Reason.ShouldBe(AlertCloseReason.Resolved);
    }

    [Fact]
    public void Nothing_open_and_nothing_detected_is_an_empty_plan()
    {
        var plan = AlertReconciliation.Plan([], []);

        plan.Inserts.ShouldBeEmpty();
        plan.Refreshes.ShouldBeEmpty();
        plan.Closes.ShouldBeEmpty();
    }

    [Fact]
    public void Two_detections_with_the_same_key_are_a_rule_bug() =>
        Should.Throw<InvalidOperationException>(() => AlertReconciliation.Plan([], [Over(1), Over(1, excess: 3)]));
}
