using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>Per-seat licenses: paid seats without an owner (US5, FR-023).</summary>
public sealed class LicenseSeatTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly NextBilling = new(2026, 4, 10);

    private async Task<(LicenseDetail License, LicenseGrantResponse[] Grants)> FiveSeatsAsync()
    {
        var license = await AdminClient.CreateAsync(License(name: "Claude Team", quantity: 5, origin: LicenseOrigin.Subscription, billing: LicenseBilling.PerSeat) with
        {
            NextBillingDate = NextBilling,
            PortalUrl = "https://claude.ai/admin",
        });
        var grants = new List<LicenseGrantResponse>();
        foreach (var name in new[] { "Ana", "Bruno", "Carla", "Davi", "Eva" })
        {
            grants.Add(await AdminClient.GrantOkAsync(license.Id, ToPerson(await Data.ManualPersonAsync(name))));
        }

        return (license, grants.ToArray());
    }

    [Fact]
    public async Task Released_seat_shows_as_paid_without_owner_with_the_next_billing()
    {
        var (license, grants) = await FiveSeatsAsync();
        (await AdminClient.DetailAsync(license.Id)).Usage.UnassignedPaidSeats.ShouldBe(0);

        await AdminClient.PostJsonAsync($"/api/license-grants/{grants[0].Id}/end", new EndGrantRequest(null, null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        var item = (await AdminClient.Get("/api/licenses").ShouldBeAsync<LicenseListItem[]>(HttpStatusCode.OK)).Single();
        item.Usage.UnassignedPaidSeats.ShouldBe(1);
        item.NextBillingDate.ShouldBe(NextBilling);
        var detail = await AdminClient.DetailAsync(license.Id);
        detail.Usage.UnassignedPaidSeats.ShouldBe(1);
        detail.NextBillingDate.ShouldBe(NextBilling);
        detail.PortalUrl.ShouldBe("https://claude.ai/admin");
    }

    [Fact]
    public async Task Reducing_the_quantity_clears_the_unassigned_seats()
    {
        var (license, grants) = await FiveSeatsAsync();
        await AdminClient.PostJsonAsync($"/api/license-grants/{grants[0].Id}/end", new EndGrantRequest(null, null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);

        var reduced = await AdminClient.PutJsonAsync($"/api/licenses/{license.Id}", ToUpdate(await AdminClient.DetailAsync(license.Id)) with { Quantity = 4 })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        reduced.Usage.UnassignedPaidSeats.ShouldBe(0);
    }

    [Fact]
    public async Task Reducing_below_the_consumption_is_accepted_and_flagged()
    {
        var (license, _) = await FiveSeatsAsync();

        var reduced = await AdminClient.PutJsonAsync($"/api/licenses/{license.Id}", ToUpdate(await AdminClient.DetailAsync(license.Id)) with { Quantity = 3 })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        reduced.Usage.Available.ShouldBe(-2);
        reduced.Usage.OverAllocated.ShouldBeTrue();
        reduced.Usage.UnassignedPaidSeats.ShouldBe(0);
    }

    [Fact]
    public async Task Fixed_cost_never_shows_unassigned_seats()
    {
        var license = await AdminClient.CreateAsync(License(quantity: 5, billing: LicenseBilling.FixedCost));

        (await AdminClient.DetailAsync(license.Id)).Usage.UnassignedPaidSeats.ShouldBe(0);
    }
}
