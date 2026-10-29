using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;

namespace Deckard.IntegrationTests.Assets;

public sealed class AssetTimelineTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Timeline_returns_every_assignment_and_status_change_with_authors()
    {
        var ana = await Data.EntraPersonAsync("Ana");
        var bruno = await Data.EntraPersonAsync("Bruno");
        var created = await (await AdminClient.PostJsonAsync("/api/assets",
            new CreateAssetRequest("NB-001", AssetType.Notebook, null, null, null, null, null, null, null, null, null))).ReadAsync<AssetDetail>();
        var id = created!.Id;

        await AdminClient.PostJsonAsync($"/api/assets/{id}/past-assignments", new PastAssignmentRequest(bruno, new(2024, 1, 1), new(2024, 6, 30), null));
        await AdminClient.PostJsonAsync($"/api/assets/{id}/assign", new AssignRequest(ana, new(2026, 1, 10), null));
        await AdminClient.PostJsonAsync($"/api/assets/{id}/correction", new CorrectionRequest("pessoa errada"));
        await AdminClient.PostJsonAsync($"/api/assets/{id}/assign", new AssignRequest(bruno, new(2026, 1, 10), null));
        await AdminClient.PostJsonAsync($"/api/assets/{id}/status", new ChangeStatusRequest(AssetStatus.InRepair, null, null));

        var timeline = await (await ViewerClient.Get($"/api/assets/{id}/timeline")).ReadAsync<AssetTimelineResponse>();

        timeline!.Assignments.Select(a => a.EndReason).ShouldBe([AssignmentEndReason.Retroactive, AssignmentEndReason.Correction, null]);
        timeline.Assignments.ShouldAllBe(a => a.CreatedBy == "admin@spin");
        timeline.Assignments[1].ClosedBy.ShouldBe("admin@spin");
        timeline.Assignments[1].Note.ShouldBe("pessoa errada");
        // Ordered by effective date in the response; by id here to check every change was recorded.
        timeline.StatusChanges.OrderBy(c => c.Id).Select(c => c.ToStatus).ShouldBe(
            [AssetStatus.InStock, AssetStatus.InUse, AssetStatus.InStock, AssetStatus.InUse, AssetStatus.InRepair]);
    }

    [Fact]
    public async Task Timeline_of_unknown_asset_is_404()
    {
        var response = await ViewerClient.Get("/api/assets/999999/timeline");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
