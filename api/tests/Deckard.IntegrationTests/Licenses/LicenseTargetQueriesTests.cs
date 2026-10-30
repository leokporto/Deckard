using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>Licenses on the person and asset screens (US4, FR-036, FR-037). "Today" is 2026-03-15.</summary>
public sealed class LicenseTargetQueriesTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Person_licenses_show_open_past_and_held()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var server = await Data.ServerAsync("SRV-TEST", environment: "test");
        var office = await AdminClient.CreateAsync(License(name: "Office", quantity: 5));
        var freshworks = await AdminClient.CreateAsync(License(name: "Freshworks", metric: LicenseMetric.Shared, quantity: null));
        var visualStudio = await AdminClient.CreateAsync(
            License(name: "Visual Studio Enterprise", metric: LicenseMetric.PerDevice, quantity: 1, origin: LicenseOrigin.VsSubscription) with
            {
                HolderPersonId = ana,
                DevTestOnly = true,
            });
        await AdminClient.GrantOkAsync(office.Id, ToPerson(ana, new DateOnly(2026, 1, 5)));
        var ended = await AdminClient.GrantOkAsync(freshworks.Id, ToPerson(ana, new DateOnly(2026, 1, 1)));
        await AdminClient.PostJsonAsync($"/api/license-grants/{ended.Id}/end", new EndGrantRequest(new DateOnly(2026, 2, 1), "saiu do suporte"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);
        var wrong = await AdminClient.GrantOkAsync(freshworks.Id, ToPerson(ana, new DateOnly(2026, 3, 1)));
        await AdminClient.PostJsonAsync($"/api/license-grants/{wrong.Id}/correction", new GrantCorrectionRequest("pessoa errada"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);
        await AdminClient.GrantOkAsync(visualStudio.Id, ToAsset(server));

        var licenses = await AdminClient.Get($"/api/persons/{ana}/licenses").ShouldBeAsync<PersonLicenses>(HttpStatusCode.OK);

        var open = licenses.Open.Single();
        open.LicenseName.ShouldBe("Office");
        open.StartDate.ShouldBe(new DateOnly(2026, 1, 5));
        var past = licenses.Past.Single();
        past.LicenseName.ShouldBe("Freshworks");
        past.EndReason.ShouldBe(GrantEndReason.Removal);
        var held = licenses.Held.Single();
        held.License.Name.ShouldBe("Visual Studio Enterprise");
        held.OpenGrants.Single().Target.Name.ShouldBe("SRV-TEST");
    }

    [Fact]
    public async Task Asset_licenses_show_cores_and_the_dev_test_restriction()
    {
        var server = await Data.ServerAsync("SRV-01", cpuCores: 16);
        var datacenter = await AdminClient.CreateAsync(
            License(name: "Windows Server Datacenter", metric: LicenseMetric.PerCore, quantity: 16, origin: LicenseOrigin.Volume));
        var visualStudio = await AdminClient.CreateAsync(
            License(name: "Visual Studio Enterprise", metric: LicenseMetric.PerDevice, quantity: 1, origin: LicenseOrigin.VsSubscription) with
            {
                DevTestOnly = true,
            });
        await AdminClient.GrantOkAsync(datacenter.Id, ToAsset(server, units: 16));
        var wrong = await AdminClient.GrantOkAsync(visualStudio.Id, ToAsset(server, start: new DateOnly(2026, 1, 1)));
        await AdminClient.PostJsonAsync($"/api/license-grants/{wrong.Id}/correction", new GrantCorrectionRequest("servidor errado"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);
        await AdminClient.GrantOkAsync(visualStudio.Id, ToAsset(server));

        var licenses = await ViewerClient.Get($"/api/assets/{server}/licenses").ShouldBeAsync<AssetLicenses>(HttpStatusCode.OK);

        licenses.Open.Count.ShouldBe(2);
        var cores = licenses.Open.Single(g => g.LicenseName == "Windows Server Datacenter");
        cores.Units.ShouldBe(16);
        cores.Metric.ShouldBe(LicenseMetric.PerCore);
        licenses.Open.Single(g => g.LicenseName == "Visual Studio Enterprise").DevTestOnly.ShouldBeTrue();
        licenses.Past.ShouldBeEmpty();
        licenses.CoveredByHost.ShouldBeNull();
    }

    [Fact]
    public async Task Virtual_server_shows_the_host_per_core_licenses_without_consuming()
    {
        var host = await Data.ServerAsync("SRV-01", cpuCores: 16);
        var vm = await Data.ServerAsync("VM-01", type: "virtual_server", hostAssetId: host);
        var datacenter = await AdminClient.CreateAsync(
            License(name: "Windows Server Datacenter", metric: LicenseMetric.PerCore, quantity: 16, origin: LicenseOrigin.Volume));
        var antivirus = await AdminClient.CreateAsync(License(name: "Bitdefender", metric: LicenseMetric.PerDevice, quantity: 10));
        await AdminClient.GrantOkAsync(datacenter.Id, ToAsset(host, units: 16));
        await AdminClient.GrantOkAsync(antivirus.Id, ToAsset(host));

        var licenses = await AdminClient.Get($"/api/assets/{vm}/licenses").ShouldBeAsync<AssetLicenses>(HttpStatusCode.OK);

        licenses.Open.ShouldBeEmpty();
        licenses.CoveredByHost!.Host.AssetTag.ShouldBe("SRV-01");
        licenses.CoveredByHost.Grants.Single().LicenseName.ShouldBe("Windows Server Datacenter");
        (await AdminClient.DetailAsync(datacenter.Id)).Usage.Consumed.ShouldBe(16);
    }

    [Fact]
    public async Task Virtual_server_without_host_or_host_without_per_core_shows_no_coverage()
    {
        var host = await Data.ServerAsync("SRV-01", cpuCores: 16);
        var hosted = await Data.ServerAsync("VM-01", type: "virtual_server", hostAssetId: host);
        var standalone = await Data.ServerAsync("VM-02", type: "virtual_server");

        (await AdminClient.Get($"/api/assets/{hosted}/licenses").ShouldBeAsync<AssetLicenses>(HttpStatusCode.OK))
            .CoveredByHost!.Grants.ShouldBeEmpty();
        (await AdminClient.Get($"/api/assets/{standalone}/licenses").ShouldBeAsync<AssetLicenses>(HttpStatusCode.OK))
            .CoveredByHost.ShouldBeNull();
    }

    [Fact]
    public async Task Per_core_granted_to_the_virtual_server_itself_consumes()
    {
        var vm = await Data.ServerAsync("VM-01", type: "virtual_server", cpuCores: 4);
        var datacenter = await AdminClient.CreateAsync(
            License(name: "Windows Server Standard", metric: LicenseMetric.PerCore, quantity: 16, origin: LicenseOrigin.Volume));
        await AdminClient.GrantOkAsync(datacenter.Id, ToAsset(vm, units: 4));

        (await AdminClient.Get($"/api/assets/{vm}/licenses").ShouldBeAsync<AssetLicenses>(HttpStatusCode.OK)).Open.Single().Units.ShouldBe(4);
        (await AdminClient.DetailAsync(datacenter.Id)).Usage.Available.ShouldBe(12);
    }

    [Fact]
    public async Task Unknown_person_or_asset_is_not_found()
    {
        (await AdminClient.Get("/api/persons/999999/licenses")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.Get("/api/assets/999999/licenses")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
