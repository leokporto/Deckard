using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.Infrastructure.Data;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Deckard.IntegrationTests.Assets;

public sealed class AssetEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static CreateAssetRequest Notebook(string tag = "NB-001", string? serial = null) =>
        new(tag, AssetType.Notebook, serial, "Dell", "Latitude", null, null, null, null, null, null);

    private async Task<AssetDetail> CreateAsync(CreateAssetRequest request)
    {
        var response = await AdminClient.PostJsonAsync("/api/assets", request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.ReadAsync<AssetDetail>())!;
    }

    [Fact]
    public async Task Create_starts_in_stock_and_records_the_initial_status()
    {
        var asset = await CreateAsync(Notebook());

        asset.Status.ShouldBe(AssetStatus.InStock);
        asset.CurrentHolder.ShouldBeNull();
        var changes = await Data.QueryAsync<string>(
            "SELECT CONCAT(COALESCE(from_status, 'null'), '>', to_status, '|', created_by) FROM asset_status_change WHERE asset_id = @Id",
            new { asset.Id });
        changes.ShouldBe(["null>in_stock|admin@spin"]);
    }

    [Fact]
    public async Task Duplicate_tag_ignoring_case_and_spaces_is_a_conflict()
    {
        await CreateAsync(Notebook("NB-001"));

        var response = await AdminClient.PostJsonAsync("/api/assets", Notebook(" nb-001 "));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadAsync<ProblemDetails>())!.Detail.ShouldBe("Já existe um ativo com esta etiqueta patrimonial.");
    }

    [Fact]
    public async Task Duplicate_serial_number_is_a_conflict_but_missing_serials_are_fine()
    {
        await CreateAsync(Notebook("NB-001", "SN1"));
        await CreateAsync(Notebook("NB-002"));
        await CreateAsync(Notebook("NB-003"));

        var response = await AdminClient.PostJsonAsync("/api/assets", Notebook("NB-004", "sn1"));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadAsync<ProblemDetails>())!.Detail.ShouldBe("Já existe um ativo com este número de série.");
    }

    [Fact]
    public async Task Server_fields_on_notebook_are_a_validation_problem()
    {
        var response = await AdminClient.PostJsonAsync("/api/assets", Notebook() with { Environment = ServerEnvironment.Production, CpuCores = 4 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Host_on_notebook_is_a_validation_problem()
    {
        var host = await CreateAsync(Notebook("SRV-1") with { Type = AssetType.PhysicalServer });

        var response = await AdminClient.PostJsonAsync("/api/assets", Notebook() with { HostAssetId = host.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Host_must_be_a_physical_server()
    {
        var notebook = await CreateAsync(Notebook("NB-001"));
        var vm = Notebook("VM-1") with { Type = AssetType.VirtualServer, HostAssetId = notebook.Id };

        var response = await AdminClient.PostJsonAsync("/api/assets", vm);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadAsync<ProblemDetails>())!.Detail.ShouldBe(AssetStore.HostMustBePhysical);
    }

    [Fact]
    public async Task Virtual_server_lists_under_its_host()
    {
        var host = await CreateAsync(Notebook("SRV-1") with { Type = AssetType.PhysicalServer, Environment = ServerEnvironment.Production, CpuCores = 16 });
        var vm = await CreateAsync(Notebook("VM-1") with { Type = AssetType.VirtualServer, HostAssetId = host.Id, CpuCores = 4 });

        vm.Host!.AssetTag.ShouldBe("SRV-1");
        var detail = await (await AdminClient.Get($"/api/assets/{host.Id}")).ReadAsync<AssetDetail>();
        detail!.HostedVms.Single().AssetTag.ShouldBe("VM-1");
    }

    [Fact]
    public async Task Update_does_not_change_type_or_status()
    {
        var asset = await CreateAsync(Notebook());

        var response = await AdminClient.PutJsonAsync($"/api/assets/{asset.Id}",
            new UpdateAssetRequest("NB-001", "SN9", "Lenovo", "T14", new DateOnly(2024, 1, 10), new DateOnly(2027, 1, 10), null, null, null, "ok"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.ReadAsync<AssetDetail>();
        updated!.Type.ShouldBe(AssetType.Notebook);
        updated.Status.ShouldBe(AssetStatus.InStock);
        updated.Model.ShouldBe("T14");
        updated.PurchaseDate.ShouldBe(new DateOnly(2024, 1, 10));
    }

    [Fact]
    public async Task Viewer_cannot_create()
    {
        var response = await ViewerClient.PostJsonAsync("/api/assets", Notebook());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
