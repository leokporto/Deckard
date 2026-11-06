using System.Net;
using System.Text.Json;
using Deckard.Api.Contracts;
using Deckard.Core.Offboarding;
using Deckard.Core.Sync;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Deckard.IntegrationTests.Offboarding;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace Deckard.IntegrationTests.Sync;

/// <summary>The Entra ID sync never undoes nor resolves an offboarding (FR-028, FR-029). "Today" is 2026-03-15.</summary>
public sealed class OffboardingSyncTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly Guid JoaoId = Guid.NewGuid();
    private static readonly Guid SpbId = Guid.NewGuid();
    private static readonly EntraSku Spb = new(SpbId, "SPB", 10);

    private static EntraUser Joao(bool enabled = true, params Guid[] skus) =>
        new(JoaoId, "João", "joao@spin.com", "joao@spin.com", "Analista", "TI", enabled, HasLicense: true, skus);

    private void DirectoryReturns(params EntraUser[] users)
    {
        Api.Directory.ListMemberUsersAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs(users);
        Api.Directory.ListSubscribedSkusAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs([Spb]);
    }

    private Task<SyncRunResponse> SyncAsync() =>
        AdminClient.PostJsonAsync("/api/sync/entra", new { }).ShouldBeAsync<SyncRunResponse>(HttpStatusCode.OK);

    private async Task<long> PersonAsync() =>
        await Data.ScalarAsync<long>("SELECT id FROM person WHERE entra_object_id = @Id", new { Id = JoaoId });

    private Task<HttpResponseMessage> CompleteAsync(long id) =>
        AdminClient.PostJsonAsync($"/api/offboardings/{id}/complete", new CompleteRequest(null));

    [Fact]
    public async Task M365_removed_in_Entra_during_the_offboarding_keeps_its_task_pending()
    {
        DirectoryReturns(Joao(skus: SpbId));
        await SyncAsync();
        var joao = await PersonAsync();
        var offboarding = await AdminClient.OpenOkAsync(joao);
        var remove = offboarding.Tasks.Single(t => t.Kind == OffboardingTaskKind.RemoveLicense);

        DirectoryReturns(Joao());
        await SyncAsync();

        var grant = await Data.QueryAsync<(string EndReason, DateTimeOffset ClosedAt)>(
            "SELECT end_reason, closed_at FROM license_grant WHERE person_id = @Id", new { Id = joao });
        grant.ShouldHaveSingleItem().EndReason.ShouldBe("sync");
        var detail = await AdminClient.OffboardingAsync(offboarding.Id);
        var task = detail.Tasks.Single(t => t.Id == remove.Id);
        task.Status.ShouldBe(OffboardingTaskStatus.Pending);
        task.Item.IsOpen.ShouldBeFalse();

        await AdminClient.ResolveAllAsync(detail);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        (await Data.QueryAsync<(string EndReason, DateTimeOffset ClosedAt)>(
            "SELECT end_reason, closed_at FROM license_grant WHERE person_id = @Id", new { Id = joao })).ShouldBe(grant);
    }

    [Fact]
    public async Task M365_assigned_in_Entra_after_the_checklist_blocks_completion()
    {
        DirectoryReturns(Joao());
        await SyncAsync();
        var joao = await PersonAsync();
        var offboarding = await AdminClient.OpenOkAsync(joao);

        DirectoryReturns(Joao(skus: SpbId));
        await SyncAsync();

        var problem = await CompleteAsync(offboarding.Id).ShouldBeAsync<ProblemDetails>(HttpStatusCode.Conflict);
        var missing = ((JsonElement)problem.Extensions["missing"]!).Deserialize<MissingItems>(TestJson.Options)!;
        missing.ItemsWithoutTask.Select(i => i.Kind).ShouldBe([OffboardingTaskKind.RemoveLicense, OffboardingTaskKind.ReduceSeat], ignoreOrder: true);
    }

    [Fact]
    public async Task Reenabled_in_Entra_stays_offboarded_in_Deckard()
    {
        DirectoryReturns(Joao(enabled: false));
        await SyncAsync();
        var joao = await PersonAsync();
        var offboarding = await AdminClient.OpenOkAsync(joao);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        var before = await Data.QueryAsync<(string Status, DateTimeOffset ClosedAt)>("SELECT status, closed_at FROM offboarding");

        DirectoryReturns(Joao(enabled: true));
        await SyncAsync();

        var person = await AdminClient.Get($"/api/persons/{joao}").ShouldBeAsync<PersonDetail>(HttpStatusCode.OK);
        person.AccountEnabled.ShouldBe(true);
        person.OffboardedOn.ShouldNotBeNull();
        (await Data.QueryAsync<(string Status, DateTimeOffset ClosedAt)>("SELECT status, closed_at FROM offboarding")).ShouldBe(before);
    }

    [Fact]
    public async Task Offboarded_person_still_licensed_in_Entra_gets_the_grant_back_from_the_sync()
    {
        DirectoryReturns(Joao(skus: SpbId));
        await SyncAsync();
        var joao = await PersonAsync();
        var offboarding = await AdminClient.OpenOkAsync(joao);
        await AdminClient.ResolveAllAsync(offboarding);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        await SyncAsync();

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM license_grant WHERE person_id = @Id AND end_date IS NULL", new { Id = joao })).ShouldBe(1);
    }

    [Fact]
    public async Task Person_removed_from_Entra_during_the_offboarding_does_not_change_it()
    {
        DirectoryReturns(Joao());
        await SyncAsync();
        var joao = await PersonAsync();
        await Data.AccessGrantAsync(await Data.AccessSystemAsync("ERP"), joao, "joao");
        var offboarding = await AdminClient.OpenOkAsync(joao);

        DirectoryReturns();
        await SyncAsync();

        (await AdminClient.Get($"/api/persons/{joao}").ShouldBeAsync<PersonDetail>(HttpStatusCode.OK)).AccountEnabled.ShouldBe(false);
        var detail = await AdminClient.OffboardingAsync(offboarding.Id);
        detail.Status.ShouldBe(OffboardingStatus.Open);
        detail.Tasks.ShouldHaveSingleItem().Status.ShouldBe(OffboardingTaskStatus.Pending);
        await AdminClient.PostAsync($"/api/offboardings/{offboarding.Id}/refresh", null, TestContext.Current.CancellationToken)
            .ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        await AdminClient.ResolveAllAsync(detail);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
    }
}
