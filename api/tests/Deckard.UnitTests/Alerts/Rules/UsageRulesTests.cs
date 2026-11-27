using Deckard.Core.Alerts;
using Deckard.Core.Alerts.Rules;
using Deckard.Core.Assets;
using Shouldly;

namespace Deckard.UnitTests.Alerts.Rules;

/// <summary>One positive and one negative case per rule of US4 (SC-001).</summary>
public class UsageRulesTests
{
    private static readonly DateOnly OffboardedOn = new(2026, 2, 28);

    [Fact]
    public void Over_allocation_reports_the_excess()
    {
        var alert = OverAllocatedRule.Detect([new OverAllocatedCandidate(7, "Office", Quantity: 2, Consumed: 3)]).ShouldHaveSingleItem();

        alert.Severity.ShouldBe(AlertSeverity.Warning);
        alert.Key.ShouldBe("over_allocated:license/7:-");
        alert.Payload.ShouldBe(new OverAllocatedPayload("Office", 2, 3, 1));
        OverAllocatedRule.Detect([new OverAllocatedCandidate(7, "Office", 2, 2)]).ShouldBeEmpty();
    }

    private static HolderCandidate Holder(bool disabled, bool offboarded) =>
        new(8, "Visual Studio", 4, "Ana", disabled, offboarded, [new GrantTarget(GrantTargetKind.Asset, 30, "SRV-TESTE")]);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void An_inactive_holder_is_one_warning_on_the_license(bool disabled, bool offboarded)
    {
        var alert = HolderInactiveRule.Detect([Holder(disabled, offboarded)]).ShouldHaveSingleItem();

        alert.Key.ShouldBe("holder_inactive:license/8:-");
        alert.LicenseId.ShouldBe(8);
        alert.PersonId.ShouldBe(4);
        var payload = (HolderInactivePayload)alert.Payload;
        payload.HolderDisabled.ShouldBe(disabled);
        payload.HolderOffboarded.ShouldBe(offboarded);
        payload.Targets.ShouldHaveSingleItem().Name.ShouldBe("SRV-TESTE");
    }

    [Fact]
    public void An_active_holder_is_no_alert() => HolderInactiveRule.Detect([Holder(false, false)]).ShouldBeEmpty();

    private static DevTestGrant Grant(bool devTestOnly = true, ServerEnvironment? environment = ServerEnvironment.Production) =>
        new(77, 8, "Visual Studio", devTestOnly, 30, "SRV-01", environment);

    [Fact]
    public void A_dev_test_license_on_a_production_server_is_critical()
    {
        var alert = DevTestInProductionRule.Detect([Grant()]).ShouldHaveSingleItem();

        alert.Severity.ShouldBe(AlertSeverity.Critical);
        alert.Key.ShouldBe("dev_test_in_production:license_grant/77:-");
        alert.LicenseId.ShouldBe(8);
        alert.AssetId.ShouldBe(30);
        alert.Payload.ShouldBe(new DevTestInProductionPayload("Visual Studio", 77, 30, "SRV-01"));
    }

    [Theory]
    [InlineData(true, ServerEnvironment.Test)]
    [InlineData(true, null)]
    [InlineData(false, ServerEnvironment.Production)]
    public void Other_environments_or_unrestricted_licenses_are_no_alert(bool devTestOnly, ServerEnvironment? environment) =>
        DevTestInProductionRule.Detect([Grant(devTestOnly, environment)]).ShouldBeEmpty();

    private static readonly PersonItem Notebook = new(PersonItemKind.Asset, 12, "NB-012", FromEntra: false);
    private static readonly PersonItem M365 = new(PersonItemKind.License, 10, "Microsoft 365 E3", FromEntra: true);

    private static PersonCandidate Person(
        bool disabled = true, DateOnly? offboardedOn = null, bool openOffboarding = false, params PersonItem[] items) =>
        new(4, "Davi", disabled, offboardedOn, openOffboarding, items);

    [Fact]
    public void A_disabled_account_with_items_and_no_offboarding_is_critical()
    {
        var alert = DisabledAccountWithItemsRule.Detect([Person(items: Notebook)]).ShouldHaveSingleItem();

        alert.Severity.ShouldBe(AlertSeverity.Critical);
        alert.Key.ShouldBe("disabled_account_with_items:person/4:-");
        alert.PersonId.ShouldBe(4);
        var payload = (DisabledAccountPayload)alert.Payload;
        payload.PersonName.ShouldBe("Davi");
        payload.Items.ShouldBe([new PersonItemRef(PersonItemKind.Asset, 12, "NB-012")]);
    }

    [Fact]
    public void A_disabled_account_is_no_alert_with_an_open_offboarding_when_offboarded_or_without_items()
    {
        DisabledAccountWithItemsRule.Detect([Person(openOffboarding: true, items: Notebook)]).ShouldBeEmpty();
        DisabledAccountWithItemsRule.Detect([Person(offboardedOn: OffboardedOn, items: Notebook)]).ShouldBeEmpty();
        DisabledAccountWithItemsRule.Detect([Person()]).ShouldBeEmpty();
        DisabledAccountWithItemsRule.Detect([Person(disabled: false, items: Notebook)]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_offboarded_person_with_items_is_critical_enabled_or_not(bool disabled)
    {
        var alert = OffboardedWithItemsRule.Detect([Person(disabled, OffboardedOn, items: M365)]).ShouldHaveSingleItem();

        alert.Key.ShouldBe("offboarded_with_items:person/4:-");
        var payload = (OffboardedPayload)alert.Payload;
        payload.OffboardedOn.ShouldBe(OffboardedOn);
        payload.Items.ShouldHaveSingleItem().FromEntra.ShouldBeTrue();
    }

    [Fact]
    public void An_offboarded_person_without_items_or_a_reinstated_one_is_no_alert()
    {
        OffboardedWithItemsRule.Detect([Person(offboardedOn: OffboardedOn)]).ShouldBeEmpty();
        OffboardedWithItemsRule.Detect([Person(disabled: false, items: M365)]).ShouldBeEmpty();
    }
}
