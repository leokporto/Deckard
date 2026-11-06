using System.Net;
using Deckard.Core.Offboarding;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>Resolving and reopening tasks (US2 scenarios 3–5; FR-013 to FR-016). "Now" is 2026-03-15 12:00 UTC.</summary>
public sealed class OffboardingTaskTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateTimeOffset Now = new(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Done_records_author_and_moment()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        var task = offboarding.Task(OffboardingTaskKind.RevokeAccess, p.ErpAccessId);

        var resolved = await AdminClient.ResolveOkAsync(task.Id, OffboardingTaskStatus.Done);

        resolved.Status.ShouldBe(OffboardingTaskStatus.Done);
        resolved.ResolvedBy.ShouldBe("admin@spin");
        resolved.ResolvedAt.ShouldBe(Now);
        resolved.Justification.ShouldBeNull();
        (await AdminClient.OffboardingAsync(offboarding.Id)).ResolvedCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Not_applicable_without_justification_is_refused(string? justification)
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);

        await AdminClient.ResolveAsync(offboarding.Tasks[0].Id, OffboardingTaskStatus.NotApplicable, justification).ShouldBeBadRequestAsync();
    }

    [Fact]
    public async Task Not_applicable_keeps_the_justification()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        var task = offboarding.Task(OffboardingTaskKind.ReduceSeat, p.SeatGrantId);

        var resolved = await AdminClient.ResolveOkAsync(task.Id, OffboardingTaskStatus.NotApplicable, "seat reatribuído a Maria");

        resolved.Justification.ShouldBe("seat reatribuído a Maria");
        resolved.Status.ShouldBe(OffboardingTaskStatus.NotApplicable);
    }

    [Fact]
    public async Task Resolving_again_replaces_the_resolution()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        var taskId = offboarding.Tasks[0].Id;
        await AdminClient.ResolveOkAsync(taskId, OffboardingTaskStatus.NotApplicable, "motivo antigo");

        var resolved = await Api.CreateClient("outro.admin@spin", "Admin").ResolveOkAsync(taskId, OffboardingTaskStatus.Done);

        resolved.ResolvedBy.ShouldBe("outro.admin@spin");
        resolved.Justification.ShouldBeNull();
    }

    [Fact]
    public async Task Reopen_returns_the_task_to_pending()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);
        var taskId = offboarding.Tasks[0].Id;
        await AdminClient.ResolveOkAsync(taskId, OffboardingTaskStatus.NotApplicable, "engano");

        var reopened = await AdminClient.PostAsync($"/api/offboarding-tasks/{taskId}/reopen", null, TestContext.Current.CancellationToken)
            .ShouldBeAsync<Deckard.Api.Contracts.OffboardingTaskResponse>(HttpStatusCode.OK);

        reopened.Status.ShouldBe(OffboardingTaskStatus.Pending);
        reopened.Justification.ShouldBeNull();
        reopened.ResolvedBy.ShouldBeNull();
        reopened.ResolvedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Invalid_status_and_missing_task()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);

        await AdminClient.ResolveAsync(offboarding.Tasks[0].Id, OffboardingTaskStatus.Pending).ShouldBeBadRequestAsync();
        await AdminClient.ResolveAsync(offboarding.Tasks[0].Id, null).ShouldBeBadRequestAsync();
        (await AdminClient.ResolveAsync(999_999, OffboardingTaskStatus.Done)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.PostAsync("/api/offboarding-tasks/999999/reopen", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Resolving_changes_no_link()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);

        await AdminClient.ResolveAllAsync(offboarding);

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM access_grant WHERE id = @Id AND end_date IS NULL", new { Id = p.ErpAccessId })).ShouldBe(1);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM license_grant WHERE person_id = @Id AND end_date IS NULL", new { Id = p.PersonId })).ShouldBe(2);
        (await AdminClient.OffboardingAsync(offboarding.Id)).CanComplete.ShouldBeTrue();
    }

    [Fact]
    public async Task Viewer_cannot_resolve_nor_reopen()
    {
        var p = await TypicalPerson.SeedAsync(Data);
        var offboarding = await AdminClient.OpenOkAsync(p.PersonId);

        (await ViewerClient.ResolveAsync(offboarding.Tasks[0].Id, OffboardingTaskStatus.Done)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostAsync($"/api/offboarding-tasks/{offboarding.Tasks[0].Id}/reopen", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
