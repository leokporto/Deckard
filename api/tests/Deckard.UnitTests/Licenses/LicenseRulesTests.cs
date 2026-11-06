using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.Core.People;
using Shouldly;

namespace Deckard.UnitTests.Licenses;

public class LicenseRulesTests
{
    private const long N1 = 1;
    private const long N2 = 2;

    private static readonly GrantTargetState ActivePerson = GrantTargetState.Person(PersonSource.Manual, isActive: true);
    private static readonly GrantTargetState Notebook = GrantTargetState.Asset(AssetStatus.InUse);

    private static LicenseState License(LicenseMetric metric, LicenseSource source = LicenseSource.Manual, bool isActive = true) =>
        new(LicenseKind.License, metric, source, isActive);

    [Theory]
    [InlineData(LicenseMetric.PerPerson, true, null)]
    [InlineData(LicenseMetric.PerPerson, false, LicenseRules.PersonOnly)]
    [InlineData(LicenseMetric.PerDevice, true, LicenseRules.AssetOnly)]
    [InlineData(LicenseMetric.PerDevice, false, null)]
    [InlineData(LicenseMetric.PerCore, true, LicenseRules.AssetOnly)]
    [InlineData(LicenseMetric.PerCore, false, null)]
    [InlineData(LicenseMetric.Shared, true, null)]
    [InlineData(LicenseMetric.Shared, false, null)]
    public void Metric_decides_the_target_type(LicenseMetric metric, bool toPerson, string? expected) =>
        LicenseRules.CheckGrant(License(metric), toPerson ? ActivePerson : Notebook).ShouldBe(expected);

    [Theory]
    [InlineData(LicenseMetric.PerCore, null, LicenseRules.UnitsRequired)]
    [InlineData(LicenseMetric.PerCore, 0, LicenseRules.UnitsRequired)]
    [InlineData(LicenseMetric.PerCore, 8, null)]
    [InlineData(LicenseMetric.PerDevice, 8, LicenseRules.UnitsNotAllowed)]
    [InlineData(LicenseMetric.PerPerson, 1, LicenseRules.UnitsNotAllowed)]
    [InlineData(LicenseMetric.Shared, null, null)]
    public void Units_only_and_always_in_per_core(LicenseMetric metric, int? units, string? expected) =>
        LicenseRules.CheckUnits(metric, units).ShouldBe(expected);

    [Fact]
    public void Package_is_never_granted() =>
        LicenseRules.CheckGrant(new LicenseState(LicenseKind.Package, null, LicenseSource.Manual, true), ActivePerson)
            .ShouldBe(LicenseRules.PackageNotGrantable);

    [Fact]
    public void Inactive_license_is_not_granted() =>
        LicenseRules.CheckGrant(License(LicenseMetric.PerPerson, isActive: false), ActivePerson).ShouldBe(LicenseRules.InactiveLicense);

    [Fact]
    public void Entra_license_takes_no_manual_grant() =>
        LicenseRules.CheckGrant(License(LicenseMetric.PerPerson, LicenseSource.Entra), ActivePerson).ShouldBe(LicenseRules.EntraManagedBySync);

    [Theory]
    [InlineData(AssetStatus.Retired)]
    [InlineData(AssetStatus.Lost)]
    public void Retired_or_lost_asset_is_refused(AssetStatus status) =>
        LicenseRules.CheckGrant(License(LicenseMetric.PerDevice), GrantTargetState.Asset(status)).ShouldBe(LicenseRules.AssetRetiredOrLost);

    [Fact]
    public void Inactive_manual_person_is_refused() =>
        LicenseRules.CheckGrant(License(LicenseMetric.PerPerson), GrantTargetState.Person(PersonSource.Manual, isActive: false))
            .ShouldBe(LicenseRules.InactivePerson);

    [Fact]
    public void Entra_person_disabled_in_the_tenant_is_accepted() =>
        LicenseRules.CheckGrant(License(LicenseMetric.PerPerson), GrantTargetState.Person(PersonSource.Entra, isActive: true))
            .ShouldBeNull();

    [Fact]
    public void Oem_without_previous_grants_is_accepted() =>
        LicenseRules.CheckOemBinding(LicenseOrigin.Oem, N1, []).ShouldBeNull();

    [Fact]
    public void Oem_removed_from_an_asset_goes_back_only_to_that_asset()
    {
        (long, GrantEndReason?)[] previous = [(N1, GrantEndReason.Removal)];

        LicenseRules.CheckOemBinding(LicenseOrigin.Oem, N1, previous).ShouldBeNull();
        LicenseRules.CheckOemBinding(LicenseOrigin.Oem, N2, previous).ShouldBe(LicenseRules.OemBound);
    }

    [Fact]
    public void Oem_open_on_another_asset_is_refused() =>
        LicenseRules.CheckOemBinding(LicenseOrigin.Oem, N2, [(N1, null)]).ShouldBe(LicenseRules.OemBound);

    [Fact]
    public void Oem_with_only_corrections_can_go_to_another_asset() =>
        LicenseRules.CheckOemBinding(LicenseOrigin.Oem, N2, [(N1, GrantEndReason.Correction)]).ShouldBeNull();

    [Fact]
    public void Non_oem_is_never_bound() =>
        LicenseRules.CheckOemBinding(LicenseOrigin.Volume, N2, [(N1, GrantEndReason.AssetRetired)]).ShouldBeNull();

    [Fact]
    public void Entra_license_is_not_deactivated_by_hand() =>
        LicenseRules.CheckDeactivate(LicenseSource.Entra, LicenseKind.License, 0).ShouldBe(LicenseRules.EntraManagedBySync);

    [Fact]
    public void Package_with_active_children_is_not_deactivated() =>
        LicenseRules.CheckDeactivate(LicenseSource.Manual, LicenseKind.Package, 2).ShouldBe(LicenseRules.PackageHasActiveChildren);

    [Fact]
    public void Package_without_active_children_is_deactivated() =>
        LicenseRules.CheckDeactivate(LicenseSource.Manual, LicenseKind.Package, 0).ShouldBeNull();

    [Fact]
    public void Entra_license_is_not_reactivated_by_hand() =>
        LicenseRules.CheckReactivate(LicenseSource.Entra).ShouldBe(LicenseRules.EntraManagedBySync);

    [Fact]
    public void License_without_parent_is_accepted() =>
        LicenseRules.CheckParent(LicenseKind.License, parentId: null, parent: null).ShouldBeNull();

    [Fact]
    public void Active_package_is_a_valid_parent() =>
        LicenseRules.CheckParent(LicenseKind.License, 10, new ParentState(LicenseKind.Package, IsActive: true)).ShouldBeNull();

    [Fact]
    public void Missing_parent_is_refused() =>
        LicenseRules.CheckParent(LicenseKind.License, 10, parent: null).ShouldBe(LicenseRules.ParentMustBePackage);

    public static TheoryData<ParentState> InvalidParents => new()
    {
        new ParentState(LicenseKind.License, IsActive: true),
        new ParentState(LicenseKind.Package, IsActive: false),
    };

    [Theory]
    [MemberData(nameof(InvalidParents))]
    public void Parent_must_be_an_active_package(ParentState parent) =>
        LicenseRules.CheckParent(LicenseKind.License, 10, parent).ShouldBe(LicenseRules.ParentMustBePackage);

    [Fact]
    public void Package_cannot_have_a_parent() =>
        LicenseRules.CheckParent(LicenseKind.Package, 10, new ParentState(LicenseKind.Package, IsActive: true))
            .ShouldBe(LicenseRules.PackageCannotHaveParent);

    [Fact]
    public void Offboarded_person_receives_no_license()
    {
        LicenseRules.CheckGrant(License(LicenseMetric.PerPerson), GrantTargetState.Person(PersonSource.Entra, true, isOffboarded: true))
            .ShouldBe(LicenseRules.OffboardedPerson);
        LicenseRules.CheckGrant(License(LicenseMetric.Shared), GrantTargetState.Person(PersonSource.Manual, true, isOffboarded: false))
            .ShouldBeNull();
    }
}
