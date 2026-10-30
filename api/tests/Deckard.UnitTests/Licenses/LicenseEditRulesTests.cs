using Deckard.Core.Licenses;
using Shouldly;

namespace Deckard.UnitTests.Licenses;

public class LicenseEditRulesTests
{
    private static readonly LicenseFields Current = new(
        ParentId: null,
        Name: "Microsoft 365 Business Premium",
        Vendor: "Microsoft",
        Metric: LicenseMetric.PerPerson,
        Quantity: 10,
        Origin: LicenseOrigin.Subscription,
        Billing: LicenseBilling.PerSeat,
        StartDate: null,
        EndDate: null,
        NextBillingDate: null,
        Cost: null,
        CostPeriod: null,
        Contract: null,
        PortalUrl: null,
        HolderPersonId: null,
        DevTestOnly: false,
        Notes: null);

    [Fact]
    public void Manual_license_without_open_grants_changes_metric_and_origin() =>
        LicenseEditRules.CheckUpdate(LicenseSource.Manual, hasOpenGrants: false, Current,
            Current with { Metric = LicenseMetric.Shared, Origin = LicenseOrigin.Volume }).ShouldBeNull();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Metric_or_origin_change_with_open_grants_is_refused(bool changeMetric)
    {
        var requested = changeMetric ? Current with { Metric = LicenseMetric.Shared } : Current with { Origin = LicenseOrigin.Volume };

        LicenseEditRules.CheckUpdate(LicenseSource.Manual, hasOpenGrants: true, Current, requested)
            .ShouldBe(LicenseEditRules.MetricOriginLocked);
    }

    [Fact]
    public void Cost_change_with_open_grants_is_accepted() =>
        LicenseEditRules.CheckUpdate(LicenseSource.Manual, hasOpenGrants: true, Current,
            Current with { Cost = 100m, CostPeriod = CostPeriod.Monthly }).ShouldBeNull();

    public static TheoryData<LicenseFields> MirroredChanges => new()
    {
        Current with { Name = "Outro nome" },
        Current with { Vendor = "Outro" },
        Current with { Quantity = 11 },
        Current with { Metric = LicenseMetric.Shared },
        Current with { Origin = LicenseOrigin.PartnerBenefit },
    };

    [Theory]
    [MemberData(nameof(MirroredChanges))]
    public void Entra_license_refuses_mirrored_field_changes(LicenseFields requested) =>
        LicenseEditRules.CheckUpdate(LicenseSource.Entra, hasOpenGrants: false, Current, requested)
            .ShouldBe(LicenseEditRules.EntraFieldsReadOnly);

    [Fact]
    public void Entra_license_accepts_every_manual_field() =>
        LicenseEditRules.CheckUpdate(LicenseSource.Entra, hasOpenGrants: true, Current, Current with
        {
            ParentId = 5,
            Billing = LicenseBilling.IncludedInPackage,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            NextBillingDate = new DateOnly(2026, 2, 1),
            Cost = 50m,
            CostPeriod = CostPeriod.Monthly,
            Contract = "CT-1",
            PortalUrl = "https://admin.microsoft.com",
            HolderPersonId = 3,
            DevTestOnly = true,
            Notes = "parte vem do pacote de parceiro",
        }).ShouldBeNull();

    [Fact]
    public void Entra_license_ignores_whitespace_only_name_difference() =>
        LicenseEditRules.CheckUpdate(LicenseSource.Entra, false, Current, Current with { Name = " Microsoft 365 Business Premium " })
            .ShouldBeNull();

    [Fact]
    public void Oem_must_be_per_device_or_per_core() =>
        LicenseEditRules.CheckUpdate(LicenseSource.Manual, false, Current, Current with { Origin = LicenseOrigin.Oem })
            .ShouldBe(LicenseEditRules.OemMetric);
}
