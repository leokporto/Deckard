using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>Packages and effective validity (US3, FR-008 to FR-011, FR-035).</summary>
public sealed class LicensePackageTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly June30 = new(2026, 6, 30);
    private static readonly DateOnly March31 = new(2026, 3, 31);

    private async Task<LicenseDetail> ChildAsync(long packageId, string name, DateOnly? endDate = null) =>
        await AdminClient.CreateAsync(License(name: name, quantity: 5, origin: LicenseOrigin.PartnerBenefit, billing: LicenseBilling.IncludedInPackage) with
        {
            ParentId = packageId,
            EndDate = endDate,
        });

    [Fact]
    public async Task Child_without_its_own_end_inherits_the_package_end()
    {
        var package = await AdminClient.CreateAsync(Package(endDate: June30));
        var inherited = await ChildAsync(package.Id, "Visual Studio Enterprise");
        var own = await ChildAsync(package.Id, "Azure DevOps", March31);

        inherited.Usage.EffectiveEndDate.ShouldBe(June30);
        inherited.Usage.EndDateInherited.ShouldBeTrue();
        inherited.Package!.Id.ShouldBe(package.Id);
        own.Usage.EffectiveEndDate.ShouldBe(March31);
        own.Usage.EndDateInherited.ShouldBeFalse();
    }

    [Fact]
    public async Task Package_without_end_leaves_the_child_without_expiry()
    {
        var package = await AdminClient.CreateAsync(Package());
        var child = await ChildAsync(package.Id, "Visual Studio Enterprise");

        child.Usage.EffectiveEndDate.ShouldBeNull();
        child.Usage.EndDateInherited.ShouldBeFalse();
    }

    [Fact]
    public async Task Renewing_the_package_moves_the_inherited_end()
    {
        var package = await AdminClient.CreateAsync(Package(endDate: June30));
        var child = await ChildAsync(package.Id, "Visual Studio Enterprise");

        var renewed = new DateOnly(2027, 6, 30);
        await AdminClient.PutJsonAsync($"/api/licenses/{package.Id}", ToUpdate(package) with { EndDate = renewed })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        (await AdminClient.DetailAsync(child.Id)).Usage.EffectiveEndDate.ShouldBe(renewed);
    }

    [Fact]
    public async Task Package_detail_shows_each_child_with_who_uses_it_and_what_is_free()
    {
        var package = await AdminClient.CreateAsync(Package(endDate: June30));
        var visualStudio = await ChildAsync(package.Id, "Visual Studio Enterprise");
        await ChildAsync(package.Id, "Azure DevOps", March31);
        await AdminClient.GrantOkAsync(visualStudio.Id, ToPerson(await Data.ManualPersonAsync("Ana"), new DateOnly(2026, 2, 1)));

        var detail = await AdminClient.DetailAsync(package.Id);

        detail.Usage.Consumed.ShouldBeNull();
        detail.Usage.Available.ShouldBeNull();
        detail.Children.Select(c => c.License.Name).ShouldBe(["Azure DevOps", "Visual Studio Enterprise"]);
        var vs = detail.Children.Single(c => c.License.Id == visualStudio.Id);
        vs.License.Usage.Available.ShouldBe(4);
        var grant = vs.OpenGrants.Single();
        grant.Target.Name.ShouldBe("Ana");
        grant.StartDate.ShouldBe(new DateOnly(2026, 2, 1));
    }

    [Fact]
    public async Task One_level_only()
    {
        var package = await AdminClient.CreateAsync(Package());
        var child = await ChildAsync(package.Id, "Visual Studio Enterprise");
        var plain = await AdminClient.CreateAsync(License(name: "Avulsa"));

        (await AdminClient.PostJsonAsync("/api/licenses", License(name: "Neta") with { ParentId = child.Id }).ShouldConflictAsync())
            .ShouldBe(LicenseRules.ParentMustBePackage);
        (await AdminClient.PutJsonAsync($"/api/licenses/{plain.Id}", ToUpdate(plain) with { ParentId = child.Id }).ShouldConflictAsync())
            .ShouldBe(LicenseRules.ParentMustBePackage);
        (await AdminClient.PutJsonAsync($"/api/licenses/{package.Id}", ToUpdate(package) with { ParentId = package.Id }).ShouldConflictAsync())
            .ShouldBe(LicenseRules.PackageCannotHaveParent);
    }

    [Fact]
    public async Task Package_is_not_granted()
    {
        var package = await AdminClient.CreateAsync(Package());

        (await AdminClient.GrantAsync(package.Id, ToPerson(await Data.ManualPersonAsync("Ana"))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.PackageNotGrantable);
    }

    [Fact]
    public async Task Package_with_active_children_is_not_deactivated()
    {
        var package = await AdminClient.CreateAsync(Package());
        var child = await ChildAsync(package.Id, "Visual Studio Enterprise");

        (await AdminClient.PostJsonAsync($"/api/licenses/{package.Id}/deactivate", new { }).ShouldConflictAsync())
            .ShouldBe(LicenseRules.PackageHasActiveChildren);

        await AdminClient.PostJsonAsync($"/api/licenses/{child.Id}/deactivate", new { }).ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);
        (await AdminClient.PostJsonAsync($"/api/licenses/{package.Id}/deactivate", new { }).ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK))
            .IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Package_update_keeps_the_package_shape()
    {
        var package = await AdminClient.CreateAsync(Package());

        await AdminClient.PutJsonAsync($"/api/licenses/{package.Id}", ToUpdate(package) with { Metric = LicenseMetric.PerPerson })
            .ShouldBeBadRequestAsync();

        (await AdminClient.DetailAsync(package.Id)).Kind.ShouldBe(LicenseKind.Package);
    }
}
