using System.Net;
using System.Text.Json;
using Deckard.Api.Contracts;
using Deckard.Core.Offboarding;
using Deckard.IntegrationTests.Access;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>"Atualizar checklist" and "Desligar" (US3 scenarios 1–5; FR-017 to FR-024). "Today" is 2026-03-15.</summary>
public sealed class OffboardingCompleteTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private Task<HttpResponseMessage> CompleteAsync(long id, DateOnly? effectiveDate = null) =>
        AdminClient.PostJsonAsync($"/api/offboardings/{id}/complete", new CompleteRequest(effectiveDate));

    private Task<HttpResponseMessage> RefreshAsync(long id) =>
        AdminClient.PostAsync($"/api/offboardings/{id}/refresh", null, TestContext.Current.CancellationToken);

    private static async Task<MissingItems> MissingAsync(Task<HttpResponseMessage> request)
    {
        var problem = await request.ShouldBeAsync<ProblemDetails>(HttpStatusCode.Conflict);
        problem.Detail.ShouldBe(OffboardingRules.PendingOrMissing);
        return ((JsonElement)problem.Extensions["missing"]!).Deserialize<MissingItems>(TestJson.Options)!;
    }

    private Task<int> OpenCountAsync(long personId) => Data.ScalarAsync<int>(
        """
        SELECT (SELECT COUNT(*) FROM asset_assignment WHERE person_id = @Id AND end_date IS NULL)
             + (SELECT COUNT(*) FROM license_grant WHERE person_id = @Id AND end_date IS NULL)
             + (SELECT COUNT(*) FROM access_grant WHERE person_id = @Id AND end_date IS NULL)
        """,
        new { Id = personId });

    private Task<int> QuantityAsync(long licenseId) =>
        Data.ScalarAsync<int>("SELECT quantity FROM license WHERE id = @Id", new { Id = licenseId });

    [Fact]
    public async Task Pending_task_refuses_completion_and_changes_nothing()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        var pending = offboarding.Task(OffboardingTaskKind.RevokeAccess, p.ErpAccessId);
        foreach (var task in offboarding.Tasks.Where(t => t.Id != pending.Id))
        {
            await AdminClient.ResolveOkAsync(task.Id, OffboardingTaskStatus.Done);
        }

        (await AdminClient.OffboardingAsync(offboarding.Id)).CanComplete.ShouldBeFalse();
        var missing = await MissingAsync(CompleteAsync(offboarding.Id));

        missing.PendingTasks.ShouldHaveSingleItem().Id.ShouldBe(pending.Id);
        missing.ItemsWithoutTask.ShouldBeEmpty();
        (await OpenCountAsync(p.PersonId)).ShouldBe(4);
        (await AdminClient.OffboardingAsync(offboarding.Id)).Status.ShouldBe(OffboardingStatus.Open);
    }

    [Fact]
    public async Task Item_granted_after_the_checklist_refuses_completion_until_refresh()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.ResolveOkAsync(offboarding.Tasks[0].Id, OffboardingTaskStatus.NotApplicable, "motivo registrado");
        await AdminClient.ResolveAllAsync(offboarding);
        var before = await AdminClient.OffboardingAsync(offboarding.Id);
        var vpn = await Data.AccessSystemAsync("VPN");
        var vpnAccess = await AdminClient.GrantAccessOkAsync(AccessRequests.AccessTo(vpn, p.PersonId, "joao.vpn"));

        var missing = await MissingAsync(CompleteAsync(offboarding.Id));

        missing.PendingTasks.ShouldBeEmpty();
        var item = missing.ItemsWithoutTask.ShouldHaveSingleItem();
        item.Kind.ShouldBe(OffboardingTaskKind.RevokeAccess);
        item.Item.Id.ShouldBe(vpnAccess.Id);
        item.Item.Label.ShouldBe("VPN · joao.vpn");
        (await OpenCountAsync(p.PersonId)).ShouldBe(5);

        var refreshed = await RefreshAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        refreshed.Tasks.Count.ShouldBe(7);
        refreshed.Task(OffboardingTaskKind.RevokeAccess, vpnAccess.Id).Status.ShouldBe(OffboardingTaskStatus.Pending);
        refreshed.ChecklistGeneratedAt.ShouldBeGreaterThanOrEqualTo(before.ChecklistGeneratedAt);
        foreach (var old in before.Tasks)
        {
            var now = refreshed.Tasks.Single(t => t.Id == old.Id);
            now.Status.ShouldBe(old.Status);
            now.Justification.ShouldBe(old.Justification);
            now.ResolvedBy.ShouldBe(old.ResolvedBy);
            now.ResolvedAt.ShouldBe(old.ResolvedAt);
        }

        (await RefreshAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK)).Tasks.Count.ShouldBe(7);
    }

    [Fact]
    public async Task Completion_closes_everything_in_one_operation()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var desktop = await Data.AssetAsync("DT-001", type: "desktop", status: "in_repair");
        await Data.OpenAssignmentAsync(desktop, p.PersonId, TypicalPerson.Start);
        var otherSeat = await Data.LicenseAsync("Figma", quantity: 4, billing: "per_seat", nextBillingDate: new DateOnly(2026, 4, 20));
        var otherSeatGrant = await Data.GrantAsync(otherSeat, personId: p.PersonId, start: TypicalPerson.Start);
        var m365 = await Data.EntraLicenseAsync("SPB", Guid.NewGuid(), 10, "Microsoft 365 Business Premium");
        await Data.GrantAsync(m365, personId: p.PersonId, start: TypicalPerson.Start, source: "entra");
        var packageAvailable = await Data.ScalarAsync<int>("SELECT available FROM v_license_usage WHERE license_id = @Id", new { Id = p.PackageLicenseId });

        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        offboarding.Tasks.Count.ShouldBe(11);
        await AdminClient.ResolveOkAsync(offboarding.Task(OffboardingTaskKind.ReduceSeat, otherSeatGrant).Id, OffboardingTaskStatus.NotApplicable, "seat repassado");
        await AdminClient.ResolveAllAsync(offboarding);

        var completed = await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        completed.Status.ShouldBe(OffboardingStatus.Completed);
        completed.EffectiveDate.ShouldBe(Today);
        completed.ClosedBy.ShouldBe("admin@spin");
        completed.ClosedAt.ShouldNotBeNull();
        (await OpenCountAsync(p.PersonId)).ShouldBe(0);

        var assignments = await Data.QueryAsync<(string EndReason, DateTime EndDate)>(
            "SELECT end_reason, end_date FROM asset_assignment WHERE person_id = @Id", new { Id = p.PersonId });
        assignments.ShouldAllBe(a => a.EndReason == "offboarding" && DateOnly.FromDateTime(a.EndDate) == Today);
        (await Data.ScalarAsync<string>("SELECT status FROM asset WHERE id = @Id", new { Id = p.NotebookId })).ShouldBe("in_stock");
        (await Data.ScalarAsync<int>(
            "SELECT COUNT(*) FROM asset_status_change WHERE asset_id = @Id AND from_status = 'in_use' AND to_status = 'in_stock'",
            new { Id = p.NotebookId })).ShouldBe(1);
        (await Data.ScalarAsync<string>("SELECT status FROM asset WHERE id = @Id", new { Id = desktop })).ShouldBe("in_repair");

        (await Data.QueryAsync<string>("SELECT end_reason FROM license_grant WHERE person_id = @Id", new { Id = p.PersonId }))
            .ShouldAllBe(r => r == "offboarding");
        (await Data.QueryAsync<string>("SELECT end_reason FROM access_grant WHERE person_id = @Id", new { Id = p.PersonId }))
            .ShouldAllBe(r => r == "offboarding");

        (await QuantityAsync(p.SeatLicenseId)).ShouldBe(4);
        (await QuantityAsync(otherSeat)).ShouldBe(4);
        (await QuantityAsync(m365)).ShouldBe(10);
        (await Data.ScalarAsync<int>("SELECT available FROM v_license_usage WHERE license_id = @Id", new { Id = p.PackageLicenseId }))
            .ShouldBe(packageAvailable + 1);
        (await Data.ScalarAsync<long>("SELECT holder_person_id FROM license WHERE id = @Id", new { Id = p.HeldLicenseId })).ShouldBe(p.PersonId);
        (await Data.ScalarAsync<int>("SELECT is_active FROM license WHERE id = @Id", new { Id = p.PackageLicenseId })).ShouldBe(1);

        var person = await AdminClient.Get($"/api/persons/{p.PersonId}").ShouldBeAsync<PersonDetail>(HttpStatusCode.OK);
        person.OffboardedOn.ShouldBe(Today);
        person.HasOpenOffboarding.ShouldBeFalse();
    }

    [Fact]
    public async Task Seat_quantity_never_goes_below_zero()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var seat = await Data.LicenseAsync("Claude Team", quantity: 0, billing: "per_seat", nextBillingDate: new DateOnly(2026, 4, 5));
        await Data.GrantAsync(seat, personId: ana);
        var offboarding = await AdminClient.OpenOkAsync(ana);
        await AdminClient.ResolveAllAsync(offboarding);

        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        (await QuantityAsync(seat)).ShouldBe(0);
    }

    [Fact]
    public async Task Seat_is_reduced_even_when_the_grant_was_ended_by_hand_before()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.PostJsonAsync($"/api/license-grants/{p.SeatGrantId}/end", new EndGrantRequest(new DateOnly(2026, 3, 10), null))
            .ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.OK);
        await AdminClient.ResolveAllAsync(offboarding);

        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        (await QuantityAsync(p.SeatLicenseId)).ShouldBe(4);
        (await Data.ScalarAsync<string>("SELECT end_reason FROM license_grant WHERE id = @Id", new { Id = p.SeatGrantId })).ShouldBe("removal");
    }

    [Fact]
    public async Task Item_closed_before_still_needs_its_task_and_is_not_closed_again()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.PostJsonAsync($"/api/assets/{p.NotebookId}/return", new { targetStatus = "in_stock", effectiveDate = "2026-03-12" })
            .ShouldBeAsync<JsonElement>(HttpStatusCode.OK);
        var closedAt = await Data.ScalarAsync<DateTimeOffset>("SELECT closed_at FROM asset_assignment WHERE asset_id = @Id", new { Id = p.NotebookId });
        var collect = offboarding.Tasks.Single(t => t.Kind == OffboardingTaskKind.CollectAsset);

        var detail = await AdminClient.OffboardingAsync(offboarding.Id);
        detail.Tasks.Single(t => t.Id == collect.Id).Item.IsOpen.ShouldBeFalse();
        foreach (var task in offboarding.Tasks.Where(t => t.Id != collect.Id))
        {
            await AdminClient.ResolveOkAsync(task.Id, OffboardingTaskStatus.Done);
        }

        (await MissingAsync(CompleteAsync(offboarding.Id))).PendingTasks.ShouldHaveSingleItem().Id.ShouldBe(collect.Id);

        await AdminClient.ResolveOkAsync(collect.Id, OffboardingTaskStatus.Done);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

        var assignment = await Data.QueryAsync<(string EndReason, DateTimeOffset ClosedAt)>(
            "SELECT end_reason, closed_at FROM asset_assignment WHERE asset_id = @Id", new { Id = p.NotebookId });
        assignment.ShouldHaveSingleItem().ShouldBe(("return", closedAt));
    }

    [Fact]
    public async Task Effective_date_rules()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.ResolveAllAsync(offboarding);

        await CompleteAsync(offboarding.Id, Today.AddDays(1)).ShouldBeBadRequestAsync();
        var detail = await CompleteAsync(offboarding.Id, new DateOnly(2026, 1, 1)).ShouldConflictAsync();
        detail.ShouldContain("15/01/2026");

        var completed = await CompleteAsync(offboarding.Id, new DateOnly(2026, 3, 1)).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        completed.EffectiveDate.ShouldBe(new DateOnly(2026, 3, 1));
        (await Data.QueryAsync<DateTime>("SELECT end_date FROM access_grant WHERE person_id = @Id", new { Id = p.PersonId }))
            .ShouldAllBe(d => DateOnly.FromDateTime(d) == new DateOnly(2026, 3, 1));
    }

    [Fact]
    public async Task Failure_in_the_last_step_applies_nothing()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        await AdminClient.ResolveAllAsync(offboarding);

        // Forces the final UPDATE of the offboarding, which runs after every other step, to fail.
        await Data.ScalarAsync<int>(
            "EXEC('CREATE TRIGGER tr_test_fail ON offboarding AFTER UPDATE AS THROW 50000, ''forced'', 1;'); SELECT 1");
        try
        {
            var response = await CompleteAsync(offboarding.Id);
            response.IsSuccessStatusCode.ShouldBeFalse();
        }
        finally
        {
            await Data.ScalarAsync<int>("DROP TRIGGER tr_test_fail; SELECT 1");
        }

        (await OpenCountAsync(p.PersonId)).ShouldBe(4);
        (await Data.ScalarAsync<string>("SELECT status FROM asset WHERE id = @Id", new { Id = p.NotebookId })).ShouldBe("in_use");
        (await QuantityAsync(p.SeatLicenseId)).ShouldBe(5);
        (await AdminClient.OffboardingAsync(offboarding.Id)).Status.ShouldBe(OffboardingStatus.Open);
    }

    [Fact]
    public async Task Completed_offboarding_accepts_no_more_changes()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var system = await Data.AccessSystemAsync("ERP");
        await Data.AccessGrantAsync(system, ana, "ana");
        var offboarding = await AdminClient.OpenOkAsync(ana);
        await AdminClient.ResolveAllAsync(offboarding);
        await CompleteAsync(offboarding.Id).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);
        var taskId = offboarding.Tasks[0].Id;

        (await RefreshAsync(offboarding.Id).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOpen);
        (await CompleteAsync(offboarding.Id).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOpen);
        (await AdminClient.ResolveAsync(taskId, OffboardingTaskStatus.Done).ShouldConflictAsync()).ShouldBe(OffboardingRules.NotOpen);
        (await AdminClient.PostAsync($"/api/offboarding-tasks/{taskId}/reopen", null, TestContext.Current.CancellationToken).ShouldConflictAsync())
            .ShouldBe(OffboardingRules.NotOpen);
        (await AdminClient.PostJsonAsync("/api/offboardings/999999/complete", new CompleteRequest(null))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Viewer_cannot_refresh_nor_complete()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var offboarding = await AdminClient.OpenOkAsync(ana);

        (await ViewerClient.PostJsonAsync($"/api/offboardings/{offboarding.Id}/complete", new CompleteRequest(null))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostAsync($"/api/offboardings/{offboarding.Id}/refresh", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
