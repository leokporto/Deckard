using System.Net;
using System.Text.Json;
using Deckard.Api.Contracts;
using Deckard.Core.Access;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Access;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>An offboarded person receives nothing; one being offboarded still does (FR-030, research R7).</summary>
public sealed class OffboardedPersonTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Offboarded_person_receives_no_asset_license_or_access()
    {
        var carla = await Data.ManualPersonAsync("Carla");
        await Data.OffboardedPersonAsync(carla, new DateOnly(2026, 3, 1));
        var notebook = await Data.AssetAsync("NB-001");
        var held = await Data.AssetAsync("NB-002", status: "in_use");
        var ana = await Data.ManualPersonAsync("Ana");
        await Data.OpenAssignmentAsync(held, ana, new DateOnly(2026, 1, 10));
        var license = await Data.LicenseAsync("Advanced Installer", quantity: 2);
        var system = await Data.AccessSystemAsync("ERP");

        (await AdminClient.PostJsonAsync($"/api/assets/{notebook}/assign", new AssignRequest(carla, null, null)).ShouldConflictAsync())
            .ShouldBe(AssetRules.OffboardedPerson);
        (await AdminClient.PostJsonAsync($"/api/assets/{held}/transfer", new TransferRequest(carla, null, null)).ShouldConflictAsync())
            .ShouldBe(AssetRules.OffboardedPerson);
        (await AdminClient.GrantAsync(license, LicenseRequests.ToPerson(carla)).ShouldConflictAsync()).ShouldBe(LicenseRules.OffboardedPerson);
        (await AdminClient.GrantAccessAsync(AccessRequests.AccessTo(system, carla)).ShouldConflictAsync()).ShouldBe(AccessRules.OffboardedPerson);
    }

    [Fact]
    public async Task Past_assignment_is_history_and_is_accepted_for_an_offboarded_person()
    {
        var carla = await Data.ManualPersonAsync("Carla");
        await Data.OffboardedPersonAsync(carla, new DateOnly(2026, 3, 1));
        var notebook = await Data.AssetAsync("NB-001");

        await AdminClient.PostJsonAsync(
                $"/api/assets/{notebook}/past-assignments",
                new PastAssignmentRequest(carla, new DateOnly(2025, 6, 1), new DateOnly(2025, 12, 1), "histórico"))
            .ShouldBeAsync<JsonElement>(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Person_being_offboarded_still_receives_items_which_block_completion()
    {
        var joao = await Data.ManualPersonAsync("João");
        var offboarding = await AdminClient.OpenOkAsync(joao);
        var notebook = await Data.AssetAsync("NB-001");
        var license = await Data.LicenseAsync("Advanced Installer", quantity: 2);
        var system = await Data.AccessSystemAsync("ERP");

        await AdminClient.PostJsonAsync($"/api/assets/{notebook}/assign", new AssignRequest(joao, null, null)).ShouldBeAsync<JsonElement>(HttpStatusCode.OK);
        await AdminClient.GrantOkAsync(license, LicenseRequests.ToPerson(joao));
        await AdminClient.GrantAccessOkAsync(AccessRequests.AccessTo(system, joao));

        var detail = await AdminClient.OffboardingAsync(offboarding.Id);
        detail.CanComplete.ShouldBeFalse();
        (await AdminClient.PostJsonAsync($"/api/offboardings/{offboarding.Id}/complete", new CompleteRequest(null))).StatusCode
            .ShouldBe(HttpStatusCode.Conflict);
    }
}
