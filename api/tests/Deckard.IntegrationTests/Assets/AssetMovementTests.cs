using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Deckard.IntegrationTests.Assets;

/// <summary>
/// US2 scenarios. "Today" is 2026-03-15 in São Paulo (DeckardApiFactory.Time).
/// </summary>
public sealed class AssetMovementTests(SqlServerFixture database) : IntegrationTest(database)
{
    private long assetId;
    private long personA;
    private long personB;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        personA = await Data.EntraPersonAsync("Ana");
        personB = await Data.EntraPersonAsync("Bruno");
        assetId = await Data.AssetAsync("NB-001");
        await SeedCreatedStatusAsync();
    }

    private Task SeedCreatedStatusAsync() =>
        Data.ScalarAsync<int>(
            """
            INSERT INTO asset_status_change (asset_id, from_status, to_status, effective_date, created_by, created_at)
            VALUES (@Id, NULL, 'in_stock', '2026-01-01', N'seed', SYSDATETIMEOFFSET());
            SELECT 1;
            """,
            new { Id = assetId });

    private Task<HttpResponseMessage> PostAsync(string action, object body) =>
        AdminClient.PostJsonAsync($"/api/assets/{assetId}/{action}", body);

    private async Task<AssetDetail> OkAsync(string action, object body)
    {
        var response = await PostAsync(action, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.ReadAsync<AssetDetail>())!;
    }

    private async Task<string> ConflictAsync(string action, object body)
    {
        var response = await PostAsync(action, body);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.ReadAsync<ProblemDetails>())!.Detail!;
    }

    private Task<IReadOnlyList<string>> AssignmentsAsync() =>
        Data.QueryAsync<string>(
            """
            SELECT CONCAT(person_id, '|', start_date, '|', COALESCE(CONVERT(varchar(10), end_date), 'open'), '|', COALESCE(end_reason, '-'))
            FROM asset_assignment WHERE asset_id = @Id ORDER BY id
            """,
            new { Id = assetId });

    [Fact]
    public async Task Assign_puts_asset_in_use_with_author()
    {
        var asset = await OkAsync("assign", new AssignRequest(personA, null, null));

        asset.Status.ShouldBe(AssetStatus.InUse);
        asset.CurrentHolder!.PersonId.ShouldBe(personA);
        asset.CurrentHolder.StartDate.ShouldBe(new DateOnly(2026, 3, 15));
        (await Data.ScalarAsync<string>("SELECT created_by FROM asset_assignment WHERE asset_id = @Id", new { Id = assetId }))
            .ShouldBe("admin@spin");
    }

    [Fact]
    public async Task Second_assign_is_refused()
    {
        await OkAsync("assign", new AssignRequest(personA, null, null));

        (await ConflictAsync("assign", new AssignRequest(personB, null, null))).ShouldBe(AssetRules.AlreadyHeld);
    }

    [Fact]
    public async Task Transfer_closes_and_opens_on_the_same_date()
    {
        await OkAsync("assign", new AssignRequest(personA, new DateOnly(2026, 1, 10), null));

        var asset = await OkAsync("transfer", new TransferRequest(personB, new DateOnly(2026, 2, 1), null));

        asset.CurrentHolder!.PersonId.ShouldBe(personB);
        (await AssignmentsAsync()).ShouldBe([$"{personA}|2026-01-10|2026-02-01|transfer", $"{personB}|2026-02-01|open|-"]);
    }

    [Fact]
    public async Task Return_defaults_to_stock_or_uses_chosen_status()
    {
        await OkAsync("assign", new AssignRequest(personA, null, null));
        (await OkAsync("return", new ReturnRequest(null, null, null))).Status.ShouldBe(AssetStatus.InStock);

        await OkAsync("assign", new AssignRequest(personA, null, null));
        var asset = await OkAsync("return", new ReturnRequest(AssetStatus.InRepair, null, null));

        asset.Status.ShouldBe(AssetStatus.InRepair);
        asset.CurrentHolder.ShouldBeNull();
    }

    [Fact]
    public async Task Repair_keeps_the_holder_and_comes_back_in_use()
    {
        await OkAsync("assign", new AssignRequest(personA, null, null));

        var inRepair = await OkAsync("status", new ChangeStatusRequest(AssetStatus.InRepair, null, null));
        inRepair.CurrentHolder!.PersonId.ShouldBe(personA);

        var back = await OkAsync("status", new ChangeStatusRequest(AssetStatus.InUse, null, null));
        back.Status.ShouldBe(AssetStatus.InUse);
        back.CurrentHolder!.PersonId.ShouldBe(personA);
    }

    [Fact]
    public async Task Lost_closes_with_loss_and_blocks_new_assign()
    {
        await OkAsync("assign", new AssignRequest(personA, null, null));

        await OkAsync("status", new ChangeStatusRequest(AssetStatus.Lost, null, null));

        (await AssignmentsAsync()).Single().ShouldEndWith("|loss");
        (await ConflictAsync("assign", new AssignRequest(personB, null, null))).ShouldBe(AssetRules.RetiredOrLost);
    }

    [Fact]
    public async Task Deactivated_contractor_cannot_receive_but_disabled_entra_person_can()
    {
        var contractor = await Data.ManualPersonAsync("Terceiro", isActive: false);
        (await ConflictAsync("assign", new AssignRequest(contractor, null, null))).ShouldBe(AssetRules.InactivePerson);

        var disabled = await Data.EntraPersonAsync("Desligado", accountEnabled: false);
        await OkAsync("assign", new AssignRequest(disabled, null, null));
    }

    [Fact]
    public async Task Correction_requires_note_and_returns_asset_to_stock()
    {
        await OkAsync("assign", new AssignRequest(personA, new DateOnly(2026, 3, 1), null));

        var withoutNote = await PostAsync("correction", new CorrectionRequest(" "));
        withoutNote.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var asset = await OkAsync("correction", new CorrectionRequest("Entregue para a pessoa errada"));
        asset.Status.ShouldBe(AssetStatus.InStock);
        (await AssignmentsAsync()).ShouldBe([$"{personA}|2026-03-01|2026-03-01|correction"]);
    }

    [Fact]
    public async Task Past_assignment_is_recorded_without_touching_current_holder()
    {
        await OkAsync("assign", new AssignRequest(personB, new DateOnly(2025, 1, 1), null));

        var overlapping = new PastAssignmentRequest(personA, new DateOnly(2024, 6, 1), new DateOnly(2025, 2, 1), null);
        (await ConflictAsync("past-assignments", overlapping)).ShouldBe(PeriodRules.Overlap);

        var asset = await OkAsync("past-assignments", new PastAssignmentRequest(personA, new DateOnly(2023, 1, 1), new DateOnly(2024, 12, 31), null));
        asset.CurrentHolder!.PersonId.ShouldBe(personB);
        asset.Status.ShouldBe(AssetStatus.InUse);
        (await AssignmentsAsync()).ShouldContain($"{personA}|2023-01-01|2024-12-31|retroactive");
    }

    [Fact]
    public async Task Past_assignment_may_touch_a_correction()
    {
        await OkAsync("assign", new AssignRequest(personA, new DateOnly(2025, 6, 1), null));
        await OkAsync("correction", new CorrectionRequest("engano"));

        await OkAsync("past-assignments", new PastAssignmentRequest(personB, new DateOnly(2025, 5, 1), new DateOnly(2025, 7, 1), null));
    }

    [Fact]
    public async Task Future_effective_date_is_a_validation_problem()
    {
        var response = await PostAsync("assign", new AssignRequest(personA, new DateOnly(2026, 3, 16), null));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Concurrent_assigns_of_the_same_asset_let_exactly_one_win()
    {
        var responses = await Task.WhenAll(
            PostAsync("assign", new AssignRequest(personA, null, null)),
            PostAsync("assign", new AssignRequest(personB, null, null)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1);
    }

    [Fact]
    public async Task Every_status_change_is_recorded()
    {
        await OkAsync("assign", new AssignRequest(personA, null, null));
        await OkAsync("status", new ChangeStatusRequest(AssetStatus.InRepair, null, null));
        await OkAsync("return", new ReturnRequest(AssetStatus.Retired, null, null));

        var changes = await Data.QueryAsync<string>(
            "SELECT CONCAT(COALESCE(from_status, 'null'), '>', to_status) FROM asset_status_change WHERE asset_id = @Id ORDER BY id",
            new { Id = assetId });
        changes.ShouldBe(["null>in_stock", "in_stock>in_use", "in_use>in_repair", "in_repair>retired"]);
    }
}
