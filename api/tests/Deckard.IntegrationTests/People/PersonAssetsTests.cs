using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;

namespace Deckard.IntegrationTests.People;

public sealed class PersonAssetsTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Current_assets_list_previous_holders_newest_first_without_corrections()
    {
        var ana = await Data.EntraPersonAsync("Ana");
        var bruno = await Data.EntraPersonAsync("Bruno");
        var carla = await Data.EntraPersonAsync("Carla");
        var asset = await Data.AssetAsync("NB-001");
        var url = $"/api/assets/{asset}";

        await AdminClient.PostJsonAsync($"{url}/past-assignments", new PastAssignmentRequest(carla, new(2023, 1, 1), new(2023, 12, 31), null));
        await AdminClient.PostJsonAsync($"{url}/assign", new AssignRequest(ana, new(2025, 1, 1), null));
        await AdminClient.PostJsonAsync($"{url}/transfer", new TransferRequest(carla, new(2025, 6, 1), null));
        await AdminClient.PostJsonAsync($"{url}/correction", new CorrectionRequest("engano"));
        await AdminClient.PostJsonAsync($"{url}/assign", new AssignRequest(bruno, new(2025, 6, 1), null));

        var response = await (await ViewerClient.Get($"/api/persons/{bruno}/assets")).ReadAsync<PersonAssetsResponse>();

        var current = response!.Current.Single();
        current.AssetTag.ShouldBe("NB-001");
        current.StartDate.ShouldBe(new DateOnly(2025, 6, 1));
        current.PreviousHolders.Select(h => $"{h.DisplayName} {h.StartDate:yyyy-MM-dd}..{h.EndDate:yyyy-MM-dd}")
            .ShouldBe(["Ana 2025-01-01..2025-06-01", "Carla 2023-01-01..2023-12-31"]);
    }

    [Fact]
    public async Task Past_assets_exclude_corrections()
    {
        var ana = await Data.EntraPersonAsync("Ana");
        var nb1 = await Data.AssetAsync("NB-001");
        var nb2 = await Data.AssetAsync("NB-002");

        await AdminClient.PostJsonAsync($"/api/assets/{nb1}/assign", new AssignRequest(ana, new(2025, 1, 1), null));
        await AdminClient.PostJsonAsync($"/api/assets/{nb1}/return", new ReturnRequest(null, new(2025, 3, 1), null));
        await AdminClient.PostJsonAsync($"/api/assets/{nb2}/assign", new AssignRequest(ana, new(2025, 4, 1), null));
        await AdminClient.PostJsonAsync($"/api/assets/{nb2}/correction", new CorrectionRequest("engano"));

        var response = await (await ViewerClient.Get($"/api/persons/{ana}/assets")).ReadAsync<PersonAssetsResponse>();

        response!.Current.ShouldBeEmpty();
        var past = response.Past.Single();
        past.AssetTag.ShouldBe("NB-001");
        past.EndReason.ShouldBe(AssignmentEndReason.Return);
    }

    [Fact]
    public async Task Unknown_person_is_404()
    {
        var response = await ViewerClient.Get("/api/persons/999999/assets");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
