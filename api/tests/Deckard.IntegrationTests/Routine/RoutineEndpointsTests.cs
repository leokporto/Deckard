using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Sync;
using Deckard.Infrastructure.Jobs;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Deckard.IntegrationTests.Routine;

/// <summary>Contract "Rotina" and "Sincronizações" (FR-002 to FR-006, FR-017; US2).</summary>
public sealed class RoutineEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static EntraUser Ana() =>
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Ana", "ana@spin.com", "ana@spin.com", null, null, true, HasLicense: true, []);

    private void DirectoryReturns(params EntraUser[] users) =>
        Api.Directory.ListMemberUsersAsync(Ct).ReturnsForAnyArgs(users);

    private async Task<RoutineStatus> StatusAsync() =>
        (await (await AdminClient.Get("/api/routine/status")).ReadAsync<RoutineStatus>())!;

    private async Task WaitUntilIdleAsync()
    {
        for (var i = 0; i < 100; i++)
        {
            if (!(await StatusAsync()).Running)
            {
                return;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException("The routine did not finish in 10 s.");
    }

    private Task<int> OpenSyncFailedAsync() =>
        Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert WHERE [rule] = 'sync_failed' AND closed_at IS NULL");

    [Fact]
    public async Task A_manual_run_is_accepted_and_runs_sync_then_evaluation()
    {
        DirectoryReturns(Ana());

        var response = await AdminClient.PostJsonAsync("/api/routine/run", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.Location!.ToString().ShouldBe("/api/routine/status");
        var accepted = await response.ReadAsync<RoutineAccepted>();
        accepted!.TriggeredBy.ShouldBe("admin@spin");
        await WaitUntilIdleAsync();
        (await Data.ScalarAsync<string>("SELECT TOP 1 triggered_by FROM sync_run ORDER BY id DESC")).ShouldBe("admin@spin");
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM person")).ShouldBe(1);
    }

    [Fact]
    public async Task A_second_run_while_one_is_running_is_refused()
    {
        var release = new TaskCompletionSource<IReadOnlyList<EntraUser>>(TaskCreationOptions.RunContinuationsAsynchronously);
        Api.Directory.ListMemberUsersAsync(Ct).ReturnsForAnyArgs(release.Task);

        (await AdminClient.PostJsonAsync("/api/routine/run", new { })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var running = await StatusAsync();
        running.Running.ShouldBeTrue();
        running.TriggeredBy.ShouldBe("admin@spin");
        running.StartedAt.ShouldNotBeNull();

        var second = await AdminClient.PostJsonAsync("/api/routine/run", new { });
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        release.SetResult([Ana()]);
        await WaitUntilIdleAsync();
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM sync_run")).ShouldBe(1);
    }

    [Fact]
    public async Task A_scheduled_run_is_recorded_as_scheduler()
    {
        DirectoryReturns(Ana());
        var routine = Api.Services.GetRequiredService<DailyRoutine>();

        (await routine.TryRunAsync(DailyRoutine.SchedulerOrigin, Ct)).ShouldBeTrue();

        (await Data.ScalarAsync<string>("SELECT TOP 1 triggered_by FROM sync_run ORDER BY id DESC")).ShouldBe("scheduler");
    }

    [Fact]
    public async Task A_failed_sync_still_evaluates_and_raises_the_alert_until_a_sync_succeeds()
    {
        Api.Directory.ListMemberUsersAsync(Ct).ThrowsAsyncForAnyArgs(new HttpRequestException("Graph indisponível"));

        await AdminClient.PostJsonAsync("/api/routine/run", new { });
        await WaitUntilIdleAsync();

        (await Data.ScalarAsync<string>("SELECT TOP 1 status FROM sync_run ORDER BY id DESC")).ShouldBe("failed");
        (await OpenSyncFailedAsync()).ShouldBe(1);

        DirectoryReturns(Ana());
        Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(5);
        await AdminClient.PostJsonAsync("/api/routine/run", new { });
        await WaitUntilIdleAsync();

        (await OpenSyncFailedAsync()).ShouldBe(0);
        (await Data.ScalarAsync<string>("SELECT close_reason FROM alert WHERE [rule] = 'sync_failed'")).ShouldBe("resolved");
    }

    [Fact]
    public async Task The_sync_history_lists_the_latest_runs_first()
    {
        var t0 = new DateTimeOffset(2026, 3, 10, 6, 0, 0, TimeSpan.Zero);
        await Data.SyncRunAsync("succeeded", t0, triggeredBy: "scheduler");
        await Data.SyncRunAsync("failed", t0.AddDays(1), error: "boom");
        await Data.SyncRunAsync("succeeded", t0.AddDays(2));

        var runs = (await (await AdminClient.Get("/api/sync/entra/runs?limit=2")).ReadAsync<SyncRunResponse[]>())!;

        runs.Select(r => r.StartedAt).ShouldBe([t0.AddDays(2), t0.AddDays(1)]);
        runs[1].Status.ShouldBe(SyncStatus.Failed);
        runs[1].ErrorMessage.ShouldBe("boom");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task The_history_limit_is_validated(int limit) =>
        (await AdminClient.Get($"/api/sync/entra/runs?limit={limit}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Theory]
    [InlineData("POST", "/api/routine/run")]
    [InlineData("GET", "/api/routine/status")]
    [InlineData("GET", "/api/sync/entra/runs")]
    public async Task Viewers_cannot_run_or_follow_the_routine(string method, string url)
    {
        var response = method == "GET" ? await ViewerClient.Get(url) : await ViewerClient.PostJsonAsync(url, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
