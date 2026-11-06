using System.Net;
using System.Text.Json;
using Deckard.Api.Contracts;
using Deckard.Core.Offboarding;
using Deckard.IntegrationTests.Access;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>Cancel an offboarding and reinstate an offboarded person (US4; FR-025 to FR-027, FR-032).</summary>
public sealed class OffboardingCancelReinstateTests(SqlServerFixture database) : IntegrationTest(database)
{
    private Task<HttpResponseMessage> CancelAsync(long id) =>
        AdminClient.PostAsync($"/api/offboardings/{id}/cancel", null, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> ReinstateAsync(long personId) =>
        AdminClient.PostAsync($"/api/persons/{personId}/reinstate", null, TestContext.Current.CancellationToken);

    private Task<int> OpenCountAsync(long personId) => Data.ScalarAsync<int>(
        """
        SELECT (SELECT COUNT(*) FROM asset_assignment WHERE person_id = @Id AND end_date IS NULL)
             + (SELECT COUNT(*) FROM license_grant WHERE person_id = @Id AND end_date IS NULL)
             + (SELECT COUNT(*) FROM access_grant WHERE person_id = @Id AND end_date IS NULL)
        """,
        new { Id = personId });

    [Fact]
    public async Task Cancel_changes_no_link_nor_task_and_keeps_the_checklist_in_history()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.ResolveOkAsync(offboarding.Tasks[0].Id, OffboardingTaskStatus.Done);
        var before = await AdminClient.OffboardingAsync(offboarding.Id);

        var cancelled = await CancelAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        cancelled.Status.ShouldBe(OffboardingStatus.Cancelled);
        cancelled.ClosedBy.ShouldBe("admin@spin");
        cancelled.ClosedAt.ShouldNotBeNull();
        cancelled.EffectiveDate.ShouldBeNull();
        cancelled.Tasks.Select(t => (t.Id, t.Status, t.ResolvedBy)).ShouldBe(before.Tasks.Select(t => (t.Id, t.Status, t.ResolvedBy)));
        (await OpenCountAsync(p.PersonId)).ShouldBe(4);

        var history = await AdminClient.Get($"/api/persons/{p.PersonId}/offboardings").ShouldBeAsync<OffboardingSummary[]>(HttpStatusCode.OK);
        history.ShouldHaveSingleItem().Status.ShouldBe(OffboardingStatus.Cancelled);
        var person = await AdminClient.Get($"/api/persons/{p.PersonId}").ShouldBeAsync<PersonDetail>(HttpStatusCode.OK);
        person.HasOpenOffboarding.ShouldBeFalse();
        person.OffboardedOn.ShouldBeNull();
    }

    [Fact]
    public async Task After_cancel_a_new_offboarding_is_generated_from_the_current_state()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var first = await AdminClient.OpenOkAsync(p.PersonId);
        await CancelAsync(first.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        var vpn = await Data.AccessSystemAsync("VPN");
        await AdminClient.GrantAccessOkAsync(AccessRequests.AccessTo(vpn, p.PersonId, "joao.vpn"));

        var second = await AdminClient.OpenOkAsync(p.PersonId);

        second.Id.ShouldNotBe(first.Id);
        second.Tasks.Count.ShouldBe(7);
        second.Tasks.ShouldAllBe(t => t.Status == OffboardingTaskStatus.Pending);
    }

    [Fact]
    public async Task Closed_offboardings_cannot_be_cancelled()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var offboarding = await AdminClient.OpenOkAsync(ana);
        await CancelAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        (await CancelAsync(offboarding.Id).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOpen);

        var bruno = await Data.ManualPersonAsync("Bruno");
        var completed = await AdminClient.OpenOkAsync(bruno);
        await AdminClient.PostJsonAsync($"/api/offboardings/{completed.Id}/complete", new CompleteRequest(null))
            .ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        (await CancelAsync(completed.Id).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOpen);
        (await CancelAsync(999_999)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reinstate_reopens_nothing_and_the_person_receives_items_again()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.ResolveAllAsync(offboarding);
        await AdminClient.PostJsonAsync($"/api/offboardings/{offboarding.Id}/complete", new CompleteRequest(null))
            .ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        var person = await ReinstateAsync(p.PersonId).ShouldBeAsync<PersonDetail>(HttpStatusCode.OK);

        person.OffboardedOn.ShouldBeNull();
        (await OpenCountAsync(p.PersonId)).ShouldBe(0);
        var reinstated = await AdminClient.OffboardingAsync(offboarding.Id);
        reinstated.Status.ShouldBe(OffboardingStatus.Completed);
        reinstated.ReinstatedBy.ShouldBe("admin@spin");
        reinstated.ReinstatedAt.ShouldNotBeNull();

        var notebook = await Data.AssetAsync("NB-NOVO");
        await AdminClient.PostJsonAsync($"/api/assets/{notebook}/assign", new AssignRequest(p.PersonId, null, null)).ShouldBeAsync<JsonElement>(HttpStatusCode.OK);
        await AdminClient.GrantOkAsync(await Data.LicenseAsync("Advanced Installer", quantity: 2), LicenseRequests.ToPerson(p.PersonId));
        await AdminClient.GrantAccessOkAsync(AccessRequests.AccessTo(p.ErpId, p.PersonId, "joao.volta"));
        (await AdminClient.OpenAsync(p.PersonId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Only_an_offboarded_person_is_reinstated()
    {
        var ana = await Data.ManualPersonAsync("Ana");

        (await ReinstateAsync(ana).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOffboarded);
        (await ReinstateAsync(999_999)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Person_list_shows_the_offboarding_situation()
    {
        var offboarded = await Data.ManualPersonAsync("Carla");
        await Data.OffboardedPersonAsync(offboarded, new DateOnly(2026, 3, 1));
        var leaving = await Data.ManualPersonAsync("João");
        await AdminClient.OpenOkAsync(leaving);
        var staying = await Data.ManualPersonAsync("Ana");

        var list = await AdminClient.Get("/api/persons").ShouldBeAsync<PersonListItem[]>(HttpStatusCode.OK);

        list.Single(p => p.Id == offboarded).OffboardedOn.ShouldBe(new DateOnly(2026, 3, 1));
        list.Single(p => p.Id == offboarded).HasOpenOffboarding.ShouldBeFalse();
        list.Single(p => p.Id == leaving).HasOpenOffboarding.ShouldBeTrue();
        list.Single(p => p.Id == leaving).OffboardedOn.ShouldBeNull();
        list.Single(p => p.Id == staying).ShouldSatisfyAllConditions(
            p => p.OffboardedOn.ShouldBeNull(),
            p => p.HasOpenOffboarding.ShouldBeFalse());
    }

    [Fact]
    public async Task Viewer_cannot_cancel_nor_reinstate()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var offboarding = await AdminClient.OpenOkAsync(ana);

        (await ViewerClient.PostAsync($"/api/offboardings/{offboarding.Id}/cancel", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostAsync($"/api/persons/{ana}/reinstate", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
