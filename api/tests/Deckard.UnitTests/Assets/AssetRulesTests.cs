using Deckard.Core.Assets;
using Shouldly;

namespace Deckard.UnitTests.Assets;

public class AssetRulesTests
{
    private const long A = 1;
    private const long B = 2;

    [Theory]
    [InlineData(AssetStatus.InStock)]
    [InlineData(AssetStatus.InRepair)]
    public void Assign_from_stock_or_repair_opens_and_goes_in_use(AssetStatus status)
    {
        var decision = AssetRules.Assign(status, holderId: null, personIsActive: true);

        decision.Allowed.ShouldBeTrue();
        decision.NewStatus.ShouldBe(AssetStatus.InUse);
        decision.OpensAssignment.ShouldBeTrue();
        decision.CloseReason.ShouldBeNull();
    }

    [Theory]
    [InlineData(AssetStatus.Retired)]
    [InlineData(AssetStatus.Lost)]
    public void Assign_refuses_retired_or_lost(AssetStatus status) =>
        AssetRules.Assign(status, null, true).Refusal.ShouldBe(AssetRules.RetiredOrLost);

    [Fact]
    public void Assign_refuses_asset_with_holder() =>
        AssetRules.Assign(AssetStatus.InUse, A, true).Refusal.ShouldBe(AssetRules.AlreadyHeld);

    [Fact]
    public void Assign_refuses_inactive_person() =>
        AssetRules.Assign(AssetStatus.InStock, null, personIsActive: false).Refusal.ShouldBe(AssetRules.InactivePerson);

    [Theory]
    [InlineData(AssetStatus.InUse)]
    [InlineData(AssetStatus.InRepair)]
    public void Transfer_closes_and_opens_keeping_status(AssetStatus status)
    {
        var decision = AssetRules.Transfer(status, A, B, true);

        decision.Allowed.ShouldBeTrue();
        decision.NewStatus.ShouldBe(status);
        decision.CloseReason.ShouldBe(AssignmentEndReason.Transfer);
        decision.OpensAssignment.ShouldBeTrue();
    }

    [Fact]
    public void Transfer_to_same_person_is_refused() =>
        AssetRules.Transfer(AssetStatus.InUse, A, A, true).Refusal.ShouldBe(AssetRules.SameHolder);

    [Fact]
    public void Transfer_without_holder_is_refused() =>
        AssetRules.Transfer(AssetStatus.InStock, null, B, true).Refusal.ShouldBe(AssetRules.NoHolder);

    [Fact]
    public void Transfer_to_inactive_person_is_refused() =>
        AssetRules.Transfer(AssetStatus.InUse, A, B, personIsActive: false).Refusal.ShouldBe(AssetRules.InactivePerson);

    [Theory]
    [InlineData(AssetStatus.InStock)]
    [InlineData(AssetStatus.InRepair)]
    [InlineData(AssetStatus.Retired)]
    [InlineData(AssetStatus.Lost)]
    public void Return_closes_with_return_and_sets_chosen_status(AssetStatus target)
    {
        var decision = AssetRules.Return(A, target);

        decision.Allowed.ShouldBeTrue();
        decision.NewStatus.ShouldBe(target);
        decision.CloseReason.ShouldBe(AssignmentEndReason.Return);
    }

    [Fact]
    public void Return_without_holder_is_refused() =>
        AssetRules.Return(null, AssetStatus.InStock).Refusal.ShouldBe(AssetRules.NoHolder);

    [Theory]
    [InlineData(AssetStatus.InStock, null)]
    [InlineData(AssetStatus.InUse, A)]
    public void Repair_keeps_the_assignment(AssetStatus status, long? holder)
    {
        var decision = AssetRules.ChangeStatus(status, holder, AssetStatus.InRepair);

        decision.Allowed.ShouldBeTrue();
        decision.CloseReason.ShouldBeNull();
        decision.OpensAssignment.ShouldBeFalse();
    }

    [Fact]
    public void Back_in_use_from_repair_with_holder() =>
        AssetRules.ChangeStatus(AssetStatus.InRepair, A, AssetStatus.InUse).NewStatus.ShouldBe(AssetStatus.InUse);

    [Theory]
    [InlineData(AssetStatus.InRepair)]
    [InlineData(AssetStatus.InStock)]
    public void In_use_without_holder_is_refused(AssetStatus status) =>
        AssetRules.ChangeStatus(status, null, AssetStatus.InUse).Refusal.ShouldBe(AssetRules.InUseNeedsHolder);

    [Fact]
    public void In_stock_with_holder_is_refused() =>
        AssetRules.ChangeStatus(AssetStatus.InRepair, A, AssetStatus.InStock).Refusal.ShouldBe(AssetRules.InStockWithHolder);

    [Theory]
    [InlineData(AssetStatus.InRepair)]
    [InlineData(AssetStatus.Retired)]
    [InlineData(AssetStatus.Lost)]
    public void In_stock_from_repair_retired_or_lost_without_holder(AssetStatus status) =>
        AssetRules.ChangeStatus(status, null, AssetStatus.InStock).Allowed.ShouldBeTrue();

    [Theory]
    [InlineData(AssetStatus.Retired, AssignmentEndReason.Retirement)]
    [InlineData(AssetStatus.Lost, AssignmentEndReason.Loss)]
    public void Retired_or_lost_closes_open_assignment(AssetStatus target, AssignmentEndReason reason)
    {
        AssetRules.ChangeStatus(AssetStatus.InUse, A, target).CloseReason.ShouldBe(reason);
        AssetRules.ChangeStatus(AssetStatus.InStock, null, target).CloseReason.ShouldBeNull();
    }

    [Fact]
    public void Same_status_is_refused() =>
        AssetRules.ChangeStatus(AssetStatus.InRepair, null, AssetStatus.InRepair).Refusal.ShouldBe(AssetRules.SameStatus);

    [Fact]
    public void Correction_closes_and_goes_to_stock()
    {
        var decision = AssetRules.Correct(A);

        decision.NewStatus.ShouldBe(AssetStatus.InStock);
        decision.CloseReason.ShouldBe(AssignmentEndReason.Correction);
    }

    [Fact]
    public void Correction_without_holder_is_refused() =>
        AssetRules.Correct(null).Refusal.ShouldBe(AssetRules.NoHolder);

    [Fact]
    public void Offboarded_person_receives_no_asset()
    {
        AssetRules.Assign(AssetStatus.InStock, null, personIsActive: true, personIsOffboarded: true).Refusal.ShouldBe(AssetRules.OffboardedPerson);
        AssetRules.Transfer(AssetStatus.InUse, A, B, personIsActive: true, personIsOffboarded: true).Refusal.ShouldBe(AssetRules.OffboardedPerson);
        AssetRules.Assign(AssetStatus.InStock, null, personIsActive: true, personIsOffboarded: false).Allowed.ShouldBeTrue();
    }
}
