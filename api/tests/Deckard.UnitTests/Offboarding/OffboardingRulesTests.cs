using Deckard.Core.Offboarding;
using Shouldly;

namespace Deckard.UnitTests.Offboarding;

public class OffboardingRulesTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    [Fact]
    public void Opening_for_an_offboarded_person_is_refused()
    {
        OffboardingRules.CheckOpen(personIsOffboarded: true).ShouldBe(OffboardingRules.AlreadyOffboarded);
        OffboardingRules.CheckOpen(personIsOffboarded: false).ShouldBeNull();
    }

    [Theory]
    [InlineData(OffboardingStatus.Open, null)]
    [InlineData(OffboardingStatus.Completed, OffboardingRules.NotOpen)]
    [InlineData(OffboardingStatus.Cancelled, OffboardingRules.NotOpen)]
    public void Only_open_offboardings_change(OffboardingStatus status, string? expected) =>
        OffboardingRules.CheckChange(status).ShouldBe(expected);

    [Theory]
    [InlineData(OffboardingTaskStatus.Done, null, null)]
    [InlineData(OffboardingTaskStatus.NotApplicable, "seat reatribuído a Maria", null)]
    [InlineData(OffboardingTaskStatus.NotApplicable, null, OffboardingRules.JustificationRequired)]
    [InlineData(OffboardingTaskStatus.NotApplicable, "", OffboardingRules.JustificationRequired)]
    [InlineData(OffboardingTaskStatus.NotApplicable, "   ", OffboardingRules.JustificationRequired)]
    [InlineData(OffboardingTaskStatus.Pending, null, OffboardingRules.InvalidResolution)]
    public void Resolution_rules(OffboardingTaskStatus target, string? justification, string? expected) =>
        OffboardingRules.CheckResolve(target, justification).ShouldBe(expected);

    [Fact]
    public void Only_offboarded_people_are_reinstated()
    {
        OffboardingRules.CheckReinstate(isOffboarded: true).ShouldBeNull();
        OffboardingRules.CheckReinstate(isOffboarded: false).ShouldBe(OffboardingRules.NotOffboarded);
    }

    [Fact]
    public void Effective_date_cannot_be_in_the_future() =>
        OffboardingRules.CheckEffectiveDate(Today.AddDays(1), Today, []).ShouldBe(OffboardingRules.FutureEffectiveDate);

    [Fact]
    public void Effective_date_cannot_precede_an_item_and_the_refusal_names_it()
    {
        var items = new[] { (new DateOnly(2026, 3, 1), "NB-0042"), (new DateOnly(2026, 3, 10), "ERP · joao") };

        OffboardingRules.CheckEffectiveDate(new DateOnly(2026, 3, 5), Today, items).ShouldNotBeNull().ShouldContain("ERP · joao");
        OffboardingRules.CheckEffectiveDate(new DateOnly(2026, 3, 10), Today, items).ShouldBeNull();
        OffboardingRules.CheckEffectiveDate(Today, Today, []).ShouldBeNull();
    }
}
