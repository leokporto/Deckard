using Deckard.Core.Alerts;
using Deckard.Core.Alerts.Rules;
using Deckard.Core.Licenses;
using Shouldly;

namespace Deckard.UnitTests.Alerts.Rules;

public class SeatsUnassignedRuleTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private static SeatCandidate Seats(int unassigned = 2, int? billingInDays = 20, LicenseBilling? billing = LicenseBilling.PerSeat) =>
        new(9, "Claude Team", billing, unassigned, billingInDays is { } d ? Today.AddDays(d) : null, "https://portal.example");

    [Fact]
    public void Unassigned_seats_with_billing_in_30_days_are_a_warning()
    {
        var alert = SeatsUnassignedRule.Detect([Seats()], Today).ShouldHaveSingleItem();

        alert.Rule.ShouldBe(AlertRule.SeatsUnassigned);
        alert.Severity.ShouldBe(AlertSeverity.Warning);
        alert.Key.ShouldBe("seats_unassigned:license/9:-");
        alert.LicenseId.ShouldBe(9);
        alert.Payload.ShouldBe(new SeatsUnassignedPayload("Claude Team", 2, Today.AddDays(20), "https://portal.example"));
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(31, false)]
    [InlineData(-2, true)]
    public void Only_a_billing_up_to_30_days_away_counts(int days, bool alerts) =>
        SeatsUnassignedRule.Detect([Seats(billingInDays: days)], Today).Count.ShouldBe(alerts ? 1 : 0);

    [Fact]
    public void No_billing_date_no_alert() => SeatsUnassignedRule.Detect([Seats(billingInDays: null)], Today).ShouldBeEmpty();

    [Fact]
    public void Other_billing_models_no_alert() =>
        SeatsUnassignedRule.Detect([Seats(billing: LicenseBilling.FixedCost)], Today).ShouldBeEmpty();

    [Fact]
    public void No_unassigned_seat_no_alert() => SeatsUnassignedRule.Detect([Seats(unassigned: 0)], Today).ShouldBeEmpty();
}
