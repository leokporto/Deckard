using Deckard.Core.Alerts;
using Shouldly;

namespace Deckard.UnitTests.Alerts;

public class AlertKeyTests
{
    [Fact]
    public void Renewal_keys_carry_band_and_target_date() =>
        AlertKey.For(AlertRule.LicenseEnd, AlertEntity.License(42), band: 30, targetDate: new DateOnly(2027, 1, 31))
            .ShouldBe("license_end:license/42:30@2027-01-31");

    [Fact]
    public void Keys_without_band_end_with_a_dash()
    {
        AlertKey.For(AlertRule.OverAllocated, AlertEntity.License(9)).ShouldBe("over_allocated:license/9:-");
        AlertKey.For(AlertRule.SyncFailed, AlertEntity.System).ShouldBe("sync_failed:system:-");
        AlertKey.For(AlertRule.DevTestInProduction, AlertEntity.LicenseGrant(77)).ShouldBe("dev_test_in_production:license_grant/77:-");
        AlertKey.For(AlertRule.DisabledAccountWithItems, AlertEntity.Person(5)).ShouldBe("disabled_account_with_items:person/5:-");
    }

    [Fact]
    public void The_entity_is_read_back_from_a_key() =>
        AlertKey.EntityOf("license_end:license/42:30@2027-01-31").ShouldBe("license/42");
}
