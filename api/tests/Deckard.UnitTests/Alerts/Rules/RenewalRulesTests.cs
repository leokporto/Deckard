using Deckard.Core.Alerts;
using Deckard.Core.Alerts.Rules;
using Deckard.Core.Licenses;
using Shouldly;

namespace Deckard.UnitTests.Alerts.Rules;

public class RenewalRulesTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private static RenewalCandidate License(
        long id = 1, DateOnly? end = null, bool inherited = false, DateOnly? billing = null, LicenseKind kind = LicenseKind.License,
        IReadOnlyList<RenewalChild>? children = null) =>
        new(id, $"L{id}", kind, end, inherited, billing, children ?? []);

    [Theory]
    [InlineData(61, null, null)]
    [InlineData(60, 60, AlertSeverity.Info)]
    [InlineData(30, 30, AlertSeverity.Warning)]
    [InlineData(7, 7, AlertSeverity.Critical)]
    [InlineData(-3, 7, AlertSeverity.Critical)]
    public void Validity_falls_in_its_band(int daysLeft, int? band, AlertSeverity? severity)
    {
        var end = Today.AddDays(daysLeft);

        var alerts = RenewalRules.DetectEnd([License(end: end)], Today);

        if (band is null)
        {
            alerts.ShouldBeEmpty();
            return;
        }

        var alert = alerts.ShouldHaveSingleItem();
        alert.Rule.ShouldBe(AlertRule.LicenseEnd);
        alert.Band.ShouldBe(band);
        alert.Severity.ShouldBe(severity!.Value);
        alert.TargetDate.ShouldBe(end);
        alert.LicenseId.ShouldBe(1);
        alert.Key.ShouldBe($"license_end:license/1:{band}@{end:yyyy-MM-dd}");
        ((LicenseEndPayload)alert.Payload).DaysLeft.ShouldBe(daysLeft);
    }

    [Fact]
    public void A_child_that_inherits_the_package_validity_has_no_alert_of_its_own() =>
        RenewalRules.DetectEnd([License(end: Today.AddDays(10), inherited: true)], Today).ShouldBeEmpty();

    [Fact]
    public void A_package_alert_lists_the_children_that_inherit_its_validity()
    {
        RenewalChild[] children = [new(2, "Microsoft 365 E3", 2), new(3, "Visio", 0)];

        var alert = RenewalRules.DetectEnd([License(id: 1, end: Today.AddDays(30), kind: LicenseKind.Package, children: children)], Today)
            .ShouldHaveSingleItem();

        var payload = (LicenseEndPayload)alert.Payload;
        payload.Kind.ShouldBe(LicenseKind.Package);
        payload.Children.ShouldBe(children);
    }

    [Fact]
    public void A_child_with_its_own_validity_has_its_own_alert()
    {
        var alerts = RenewalRules.DetectEnd(
            [License(id: 1, end: Today.AddDays(30), kind: LicenseKind.Package), License(id: 2, end: Today.AddDays(5))], Today);

        alerts.Select(a => a.LicenseId).ShouldBe([1L, 2L]);
    }

    [Fact]
    public void Billing_and_validity_are_separate_alerts()
    {
        var license = License(end: Today.AddDays(20), billing: Today.AddDays(20));

        var end = RenewalRules.DetectEnd([license], Today).ShouldHaveSingleItem();
        var billing = RenewalRules.DetectBilling([license], Today).ShouldHaveSingleItem();

        billing.Rule.ShouldBe(AlertRule.LicenseBilling);
        billing.Band.ShouldBe(30);
        billing.Key.ShouldNotBe(end.Key);
        ((LicenseBillingPayload)billing.Payload).DaysLeft.ShouldBe(20);
    }

    [Fact]
    public void Without_dates_there_is_no_alert()
    {
        RenewalRules.DetectEnd([License()], Today).ShouldBeEmpty();
        RenewalRules.DetectBilling([License()], Today).ShouldBeEmpty();
    }
}
