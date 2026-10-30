using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Sync;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Deckard.IntegrationTests.Sync;

public sealed class EntraSyncTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly Guid AnaId = Guid.NewGuid();
    private static readonly Guid BrunoId = Guid.NewGuid();

    private static EntraUser Ana(bool enabled = true) =>
        new(AnaId, "Ana", "ana@spin.com", "ana@spin.com", "Analista", "TI", enabled, HasLicense: true, []);

    private static EntraUser Bruno() =>
        new(BrunoId, "Bruno", "bruno@spin.com", "bruno@spin.com", null, null, true, HasLicense: true, []);

    private void DirectoryReturns(params EntraUser[] users) =>
        Api.Directory.ListMemberUsersAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs(users);

    private Task<HttpResponseMessage> SyncAsync() => AdminClient.PostJsonAsync("/api/sync/entra", new { });

    [Fact]
    public async Task First_run_creates_people_and_records_the_run()
    {
        DirectoryReturns(Ana(), Bruno());

        var response = await SyncAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var run = await response.ReadAsync<SyncRunResponse>();
        run!.Status.ShouldBe(SyncStatus.Succeeded);
        run.CreatedCount.ShouldBe(2);
        run.TriggeredBy.ShouldBe("admin@spin");
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM person WHERE source = 'entra'")).ShouldBe(2);
    }

    [Fact]
    public async Task Second_identical_run_changes_nothing()
    {
        DirectoryReturns(Ana(), Bruno());
        await SyncAsync();
        var updatedAt = await Data.QueryAsync<DateTimeOffset>("SELECT updated_at FROM person ORDER BY id");
        Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(5);

        var run = await (await SyncAsync()).ReadAsync<SyncRunResponse>();

        run!.CreatedCount.ShouldBe(0);
        run.UpdatedCount.ShouldBe(0);
        run.DisabledCount.ShouldBe(0);
        (await Data.QueryAsync<DateTimeOffset>("SELECT updated_at FROM person ORDER BY id")).ShouldBe(updatedAt);
    }

    [Fact]
    public async Task Disabled_person_keeps_assignments()
    {
        var ana = await Data.EntraPersonAsync("Ana", "ana@spin.com", objectId: AnaId);
        var asset = await Data.AssetAsync("NB-001", status: "in_use");
        await Data.OpenAssignmentAsync(asset, ana, new DateOnly(2026, 1, 10));
        DirectoryReturns(Ana(enabled: false));

        var run = await (await SyncAsync()).ReadAsync<SyncRunResponse>();

        run!.DisabledCount.ShouldBe(1);
        (await Data.ScalarAsync<bool>("SELECT account_enabled FROM person WHERE id = @Id", new { Id = ana })).ShouldBeFalse();
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM asset_assignment WHERE person_id = @Id AND end_date IS NULL", new { Id = ana })).ShouldBe(1);
    }

    [Fact]
    public async Task Directory_failure_records_a_failed_run_and_changes_nothing()
    {
        await Data.EntraPersonAsync("Ana", "ana@spin.com", objectId: AnaId);
        Api.Directory.ListMemberUsersAsync(TestContext.Current.CancellationToken).ThrowsAsyncForAnyArgs(new HttpRequestException("Graph indisponível"));

        var response = await SyncAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var problem = await response.ReadAsync<ProblemDetails>();
        problem!.Extensions.ShouldContainKey("syncRunId");
        (await Data.ScalarAsync<string>("SELECT status FROM sync_run")).ShouldBe("failed");
        (await Data.ScalarAsync<string>("SELECT error_message FROM sync_run")).ShouldBe("Graph indisponível");
        (await Data.ScalarAsync<bool>("SELECT account_enabled FROM person")).ShouldBeTrue();
    }

    [Fact]
    public async Task Sync_while_another_holds_the_lock_is_a_conflict()
    {
        DirectoryReturns(Ana());

        // Simulates a run in progress: another transaction holds the same application lock.
        await using (await Database.HoldSyncLockAsync())
        {
            var response = await SyncAsync();

            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        (await SyncAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Viewer_cannot_sync()
    {
        var response = await ViewerClient.PostJsonAsync("/api/sync/entra", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Last_run_is_null_before_any_sync_and_then_the_latest()
    {
        (await (await ViewerClient.Get("/api/sync/entra/last")).ReadAsync<LastSyncResponse>())!.Run.ShouldBeNull();

        DirectoryReturns(Ana());
        await SyncAsync();

        var last = await (await ViewerClient.Get("/api/sync/entra/last")).ReadAsync<LastSyncResponse>();
        last!.Run!.CreatedCount.ShouldBe(1);
    }
}
