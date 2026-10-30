using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>
/// Contract "Concessões", US1 scenarios 1–10 and 12. "Today" is 2026-03-15 in São Paulo.
/// </summary>
public sealed class LicenseGrantTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    [Fact]
    public async Task Granting_beyond_the_quantity_is_accepted_and_flagged()
    {
        var license = await AdminClient.CreateAsync(License(quantity: 2));
        await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana")));
        await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Bruno")));

        var full = await AdminClient.DetailAsync(license.Id);
        full.Usage.Consumed.ShouldBe(2);
        full.Usage.Available.ShouldBe(0);
        full.Usage.OverAllocated.ShouldBeFalse();

        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Carla")));
        grant.StartDate.ShouldBe(Today);
        grant.CreatedBy.ShouldBe("admin@spin");

        var over = await AdminClient.DetailAsync(license.Id);
        over.Usage.Available.ShouldBe(-1);
        over.Usage.OverAllocated.ShouldBeTrue();
    }

    [Fact]
    public async Task Per_core_consumes_the_granted_cores()
    {
        var license = await AdminClient.CreateAsync(License(name: "Windows Server Datacenter", metric: LicenseMetric.PerCore, quantity: 16, origin: LicenseOrigin.Volume));
        await AdminClient.GrantOkAsync(license.Id, ToAsset(await Data.ServerAsync("SRV-01", cpuCores: 16), units: 16));

        (await AdminClient.DetailAsync(license.Id)).Usage.Available.ShouldBe(0);

        await AdminClient.GrantOkAsync(license.Id, ToAsset(await Data.ServerAsync("SRV-02", cpuCores: 8), units: 8));

        var usage = (await AdminClient.DetailAsync(license.Id)).Usage;
        usage.Consumed.ShouldBe(24);
        usage.Available.ShouldBe(-8);
        usage.OverAllocated.ShouldBeTrue();
    }

    [Fact]
    public async Task Shared_license_shows_who_uses_it_and_no_availability()
    {
        var license = await AdminClient.CreateAsync(License(name: "Freshworks", metric: LicenseMetric.Shared, quantity: null));
        foreach (var name in new[] { "Ana", "Bruno", "Carla" })
        {
            await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync(name)));
        }

        var detail = await AdminClient.DetailAsync(license.Id);
        detail.Usage.Consumed.ShouldBe(3);
        detail.Usage.Available.ShouldBeNull();
        detail.OpenGrants.Select(g => g.Target.Name).ShouldBe(["Ana", "Bruno", "Carla"], ignoreOrder: true);
    }

    [Fact]
    public async Task Ending_keeps_the_grant_in_history_and_frees_the_unit()
    {
        var license = await AdminClient.CreateAsync(License(quantity: 1));
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana"), new DateOnly(2026, 2, 1)));

        var ended = await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(new DateOnly(2026, 3, 10), "saiu do projeto"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        ended.EndDate.ShouldBe(new DateOnly(2026, 3, 10));
        ended.EndReason.ShouldBe(GrantEndReason.Removal);
        ended.ClosedBy.ShouldBe("admin@spin");
        ended.ClosedAt.ShouldNotBeNull();

        var detail = await AdminClient.DetailAsync(license.Id);
        detail.Usage.Available.ShouldBe(1);
        detail.ClosedGrants.Single().Id.ShouldBe(grant.Id);
    }

    [Fact]
    public async Task Second_open_grant_to_the_same_target_is_refused()
    {
        var license = await AdminClient.CreateAsync(License());
        var ana = await Data.ManualPersonAsync("Ana");
        await AdminClient.GrantOkAsync(license.Id, ToPerson(ana));

        (await AdminClient.GrantAsync(license.Id, ToPerson(ana)).ShouldConflictAsync())
            .ShouldBe("Esta licença já está concedida a esta pessoa.");
    }

    [Fact]
    public async Task Overlapping_a_closed_period_is_refused()
    {
        var license = await AdminClient.CreateAsync(License());
        var ana = await Data.ManualPersonAsync("Ana");
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(ana, new DateOnly(2026, 1, 1)));
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(new DateOnly(2026, 2, 1), null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        await AdminClient.GrantAsync(license.Id, ToPerson(ana, new DateOnly(2026, 1, 15))).ShouldConflictAsync();
        await AdminClient.GrantOkAsync(license.Id, ToPerson(ana, new DateOnly(2026, 2, 1)));
    }

    public static TheoryData<GrantRequest> InvalidGrants => new()
    {
        new GrantRequest(1, 1, null, null, null),
        new GrantRequest(null, null, null, null, null),
        new GrantRequest(1, null, null, new DateOnly(2026, 3, 16), null),
        new GrantRequest(null, 1, 0, null, null),
    };

    [Theory]
    [MemberData(nameof(InvalidGrants))]
    public async Task Invalid_grant_is_a_validation_problem(GrantRequest request)
    {
        var license = await AdminClient.CreateAsync(License(metric: LicenseMetric.Shared, quantity: null));

        await AdminClient.GrantAsync(license.Id, request).ShouldBeBadRequestAsync();
    }

    [Fact]
    public async Task Units_follow_the_metric()
    {
        var perCore = await AdminClient.CreateAsync(License(metric: LicenseMetric.PerCore, quantity: 16, origin: LicenseOrigin.Volume));
        var perPerson = await AdminClient.CreateAsync(License(name: "Outra"));
        var server = await Data.ServerAsync("SRV-01", cpuCores: 16);

        await AdminClient.GrantAsync(perCore.Id, ToAsset(server)).ShouldBeBadRequestAsync();
        await AdminClient.GrantAsync(perPerson.Id, new GrantRequest(await Data.ManualPersonAsync("Ana"), null, 4, null, null)).ShouldBeBadRequestAsync();
    }

    [Fact]
    public async Task Ending_before_the_start_is_refused()
    {
        var license = await AdminClient.CreateAsync(License());
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana"), new DateOnly(2026, 3, 1)));

        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(new DateOnly(2026, 2, 1), null))
            .ShouldConflictAsync();
    }

    [Fact]
    public async Task Correction_leaves_an_empty_period_out_of_the_consumption()
    {
        var license = await AdminClient.CreateAsync(License(quantity: 1));
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana"), new DateOnly(2026, 3, 1)));

        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/correction", new GrantCorrectionRequest(" "))
            .ShouldBeBadRequestAsync();

        var corrected = await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/correction", new GrantCorrectionRequest("pessoa errada"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        corrected.EndReason.ShouldBe(GrantEndReason.Correction);
        corrected.EndDate.ShouldBe(corrected.StartDate);
        corrected.Note.ShouldBe("pessoa errada");
        (await AdminClient.DetailAsync(license.Id)).Usage.Available.ShouldBe(1);
    }

    [Fact]
    public async Task Ending_a_closed_grant_is_refused()
    {
        var license = await AdminClient.CreateAsync(License());
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana")));
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(null, null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(null, null)).ShouldConflictAsync();
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/correction", new GrantCorrectionRequest("x")).ShouldConflictAsync();
    }

    [Fact]
    public async Task Metric_decides_the_target_type()
    {
        var perPerson = await AdminClient.CreateAsync(License());
        var perDevice = await AdminClient.CreateAsync(License(name: "Bitdefender", metric: LicenseMetric.PerDevice, quantity: 5, origin: LicenseOrigin.Subscription));

        (await AdminClient.GrantAsync(perPerson.Id, ToAsset(await Data.AssetAsync("NB-001"))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.PersonOnly);
        (await AdminClient.GrantAsync(perDevice.Id, ToPerson(await Data.ManualPersonAsync("Ana"))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.AssetOnly);
    }

    [Fact]
    public async Task Oem_stays_with_its_first_asset()
    {
        var oem = await AdminClient.CreateAsync(License(name: "Windows 11 Pro OEM", metric: LicenseMetric.PerDevice, quantity: 1, origin: LicenseOrigin.Oem));
        var n1 = await Data.AssetAsync("NB-001", status: "in_use");
        var n2 = await Data.AssetAsync("NB-002", status: "in_use");

        var grant = await AdminClient.GrantOkAsync(oem.Id, ToAsset(n1, start: new DateOnly(2026, 1, 1)));
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(new DateOnly(2026, 2, 1), null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        (await AdminClient.GrantAsync(oem.Id, ToAsset(n2)).ShouldConflictAsync()).ShouldBe(LicenseRules.OemBound);
        await AdminClient.GrantOkAsync(oem.Id, ToAsset(n1));
    }

    [Fact]
    public async Task Oem_corrected_on_the_wrong_asset_goes_to_the_right_one()
    {
        var oem = await AdminClient.CreateAsync(License(name: "Windows 11 Pro OEM", metric: LicenseMetric.PerDevice, quantity: 1, origin: LicenseOrigin.Oem));
        var wrong = await AdminClient.GrantOkAsync(oem.Id, ToAsset(await Data.AssetAsync("NB-001")));
        await AdminClient.PostJsonAsync($"/api/license-grants/{wrong.Id}/correction", new GrantCorrectionRequest("notebook errado"))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        await AdminClient.GrantOkAsync(oem.Id, ToAsset(await Data.AssetAsync("NB-002")));
    }

    [Fact]
    public async Task Unusable_licenses_and_targets_are_refused()
    {
        var package = await AdminClient.CreateAsync(Package());
        var inactive = await Data.LicenseAsync("Antiga", isActive: false);
        var perDevice = await AdminClient.CreateAsync(License(name: "Bitdefender", metric: LicenseMetric.PerDevice, quantity: 5));
        var perPerson = await AdminClient.CreateAsync(License());
        var ana = await Data.ManualPersonAsync("Ana");

        (await AdminClient.GrantAsync(package.Id, ToPerson(ana)).ShouldConflictAsync()).ShouldBe(LicenseRules.PackageNotGrantable);
        (await AdminClient.GrantAsync(inactive, ToPerson(ana)).ShouldConflictAsync()).ShouldBe(LicenseRules.InactiveLicense);
        (await AdminClient.GrantAsync(perDevice.Id, ToAsset(await Data.AssetAsync("NB-001", status: "retired"))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.AssetRetiredOrLost);
        (await AdminClient.GrantAsync(perPerson.Id, ToPerson(await Data.ManualPersonAsync("Bruno", isActive: false))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.InactivePerson);
    }

    [Fact]
    public async Task Disabled_entra_person_and_expired_license_are_accepted()
    {
        var expired = await Data.LicenseAsync("Vencida", quantity: 5, endDate: new DateOnly(2025, 12, 31));
        var disabled = await Data.EntraPersonAsync("Davi", accountEnabled: false);

        await AdminClient.GrantOkAsync(expired, ToPerson(disabled));
    }

    [Fact]
    public async Task Viewer_cannot_grant_end_or_correct()
    {
        var license = await AdminClient.CreateAsync(License());
        var grant = await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Ana")));

        (await ViewerClient.GrantAsync(license.Id, ToPerson(await Data.ManualPersonAsync("Bruno")))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(null, null))).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostJsonAsync($"/api/license-grants/{grant.Id}/correction", new GrantCorrectionRequest("x"))).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
    }
}
