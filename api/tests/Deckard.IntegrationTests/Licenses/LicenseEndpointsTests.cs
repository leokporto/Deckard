using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>
/// Contract "Licenças" (US1). "Today" is 2026-03-15 in São Paulo (DeckardApiFactory.Time).
/// </summary>
public sealed class LicenseEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Create_registers_a_manual_license_with_computed_usage()
    {
        var license = await AdminClient.CreateAsync(License(quantity: 2));

        license.Source.ShouldBe(LicenseSource.Manual);
        license.IsActive.ShouldBeTrue();
        license.Usage.Consumed.ShouldBe(0);
        license.Usage.Available.ShouldBe(2);
        license.Usage.OverAllocated.ShouldBeFalse();
        license.OpenGrants.ShouldBeEmpty();
    }

    public static TheoryData<CreateLicenseRequest> InvalidRequests => new()
    {
        License(name: ""),
        License(name: new string('x', 201)),
        License() with { Kind = null },
        License() with { Metric = null },
        License(quantity: -1),
        License(quantity: null),
        License(metric: LicenseMetric.PerPerson, origin: LicenseOrigin.Oem),
        License(billing: LicenseBilling.IncludedInPackage),
        License(billing: LicenseBilling.PerSeat),
        License() with { StartDate = new DateOnly(2026, 6, 1), EndDate = new DateOnly(2026, 1, 1) },
        License() with { Cost = 10m },
        License() with { Cost = -1m, CostPeriod = CostPeriod.Monthly },
        License() with { PortalUrl = "portal.vendor.com" },
        License() with { PortalUrl = "ftp://portal.vendor.com" },
        Package() with { Metric = LicenseMetric.PerPerson },
        Package() with { Quantity = 1 },
        Package() with { ParentId = 1 },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_create_is_a_validation_problem(CreateLicenseRequest request) =>
        await AdminClient.PostJsonAsync("/api/licenses", request).ShouldBeBadRequestAsync();

    [Fact]
    public async Task Shared_license_needs_no_quantity()
    {
        var license = await AdminClient.CreateAsync(License(metric: LicenseMetric.Shared, quantity: null));

        license.Usage.Available.ShouldBeNull();
    }

    [Fact]
    public async Task Missing_holder_is_a_conflict() =>
        await AdminClient.PostJsonAsync("/api/licenses", License() with { HolderPersonId = 999_999 }).ShouldConflictAsync();

    [Fact]
    public async Task Metric_cannot_change_while_a_grant_is_open()
    {
        var license = await AdminClient.CreateAsync(License());
        var ana = await Data.ManualPersonAsync("Ana");
        await AdminClient.GrantOkAsync(license.Id, ToPerson(ana));

        var detail = await AdminClient.PutJsonAsync($"/api/licenses/{license.Id}", ToUpdate(license) with { Metric = LicenseMetric.Shared })
            .ShouldConflictAsync();

        detail.ShouldBe(LicenseEditRules.MetricOriginLocked);
    }

    [Fact]
    public async Task Metric_changes_without_open_grants()
    {
        var license = await AdminClient.CreateAsync(License());

        var updated = await AdminClient.PutJsonAsync($"/api/licenses/{license.Id}", ToUpdate(license) with { Metric = LicenseMetric.Shared })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        updated.Metric.ShouldBe(LicenseMetric.Shared);
    }

    [Fact]
    public async Task List_and_detail()
    {
        await AdminClient.CreateAsync(License(name: "Freshworks", metric: LicenseMetric.Shared, quantity: null));
        var created = await AdminClient.CreateAsync(License(name: "Advanced Installer"));

        var list = await AdminClient.Get("/api/licenses").ShouldBeAsync<LicenseListItem[]>(HttpStatusCode.OK);
        list.Select(l => l.Name).ShouldBe(["Advanced Installer", "Freshworks"]);

        (await AdminClient.DetailAsync(created.Id)).Name.ShouldBe("Advanced Installer");
        (await AdminClient.Get("/api/licenses/999999")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deactivate_ends_open_grants_and_reactivate_does_not_reopen_them()
    {
        var license = await AdminClient.CreateAsync(License(name: "Freshworks", metric: LicenseMetric.Shared, quantity: null));
        foreach (var name in new[] { "Ana", "Bruno" })
        {
            await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync(name)));
        }

        var deactivated = await AdminClient.PostJsonAsync($"/api/licenses/{license.Id}/deactivate", new { })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        deactivated.IsActive.ShouldBeFalse();
        deactivated.OpenGrants.ShouldBeEmpty();
        deactivated.ClosedGrants.Count.ShouldBe(2);
        deactivated.ClosedGrants.ShouldAllBe(g => g.EndReason == GrantEndReason.LicenseDeactivated && g.ClosedBy == "admin@spin");

        var reactivated = await AdminClient.PostJsonAsync($"/api/licenses/{license.Id}/reactivate", new { })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        reactivated.IsActive.ShouldBeTrue();
        reactivated.OpenGrants.ShouldBeEmpty();
    }

    [Fact]
    public async Task Viewer_reads_every_field_but_changes_nothing()
    {
        var license = await AdminClient.CreateAsync(License() with
        {
            Cost = 1234.56m,
            CostPeriod = CostPeriod.Yearly,
            Contract = "CT-2026-01",
            PortalUrl = "https://portal.vendor.com",
        });

        var read = await ViewerClient.DetailAsync(license.Id);
        read.Cost.ShouldBe(1234.56m);
        read.Contract.ShouldBe("CT-2026-01");
        read.PortalUrl.ShouldBe("https://portal.vendor.com");

        (await ViewerClient.PostJsonAsync("/api/licenses", License())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PutJsonAsync($"/api/licenses/{license.Id}", ToUpdate(license))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostJsonAsync($"/api/licenses/{license.Id}/deactivate", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Account_without_role_is_forbidden() =>
        (await Api.CreateClient("semacesso@spin").Get("/api/licenses")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
}
