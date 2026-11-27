using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Alerts;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;

namespace Deckard.IntegrationTests.Alerts;

/// <summary>Contract "Avisos" (FR-022 to FR-026), with alerts seeded straight into the database.</summary>
public sealed class AlertEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateTimeOffset Day1 = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day2 = Day1.AddDays(1);
    private static readonly DateTimeOffset Day3 = Day1.AddDays(2);

    private async Task<AlertItem[]> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.Get($"/api/alerts{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.ReadAsync<AlertItem[]>())!;
    }

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (await (await client.Get("/api/alerts/unread-count")).ReadAsync<UnreadCount>())!.Count;

    private async Task<(long Info, long Warning, long Critical, long Closed, long LicenseId, long PersonId, long AssetId)> SeedAsync()
    {
        var licenseId = await Data.LicenseAsync("Office");
        var personId = await Data.EntraPersonAsync("Ana", accountEnabled: false);
        var assetId = await Data.ServerAsync("SRV-01");
        var info = await Data.AlertAsync(
            "license_end", "info", "license_end:license/1:60@2026-05-01", """{"licenseName":"Office"}""",
            licenseId: licenseId, band: 60, targetDate: new DateOnly(2026, 5, 1), openedAt: Day3);
        var warning = await Data.AlertAsync(
            "holder_inactive", "warning", "holder_inactive:license/1:-", licenseId: licenseId, personId: personId, openedAt: Day1);
        var critical = await Data.AlertAsync(
            "dev_test_in_production", "critical", "dev_test_in_production:license_grant/9:-", licenseId: licenseId, assetId: assetId, openedAt: Day2);
        var closed = await Data.AlertAsync(
            "over_allocated", "warning", "over_allocated:license/1:-", licenseId: licenseId, openedAt: Day1, closedAt: Day2, closeReason: "resolved");
        return (info, warning, critical, closed, licenseId, personId, assetId);
    }

    [Fact]
    public async Task Open_alerts_come_by_severity_then_newest_with_the_payload()
    {
        var seed = await SeedAsync();

        var alerts = await ListAsync(AdminClient);

        alerts.Select(a => a.Id).ShouldBe([seed.Critical, seed.Warning, seed.Info]);
        var info = alerts.Last();
        info.Rule.ShouldBe(AlertRule.LicenseEnd);
        info.Severity.ShouldBe(AlertSeverity.Info);
        info.Band.ShouldBe(60);
        info.TargetDate.ShouldBe(new DateOnly(2026, 5, 1));
        info.Payload.GetProperty("licenseName").GetString().ShouldBe("Office");
        info.Read.ShouldBeFalse();
    }

    [Fact]
    public async Task Filters_narrow_the_list()
    {
        var seed = await SeedAsync();

        (await ListAsync(AdminClient, "?severity=critical")).ShouldHaveSingleItem().Id.ShouldBe(seed.Critical);
        (await ListAsync(AdminClient, "?rule=holder_inactive")).ShouldHaveSingleItem().Id.ShouldBe(seed.Warning);
        (await ListAsync(AdminClient, $"?personId={seed.PersonId}")).ShouldHaveSingleItem().Id.ShouldBe(seed.Warning);
        (await ListAsync(AdminClient, $"?assetId={seed.AssetId}")).ShouldHaveSingleItem().Id.ShouldBe(seed.Critical);
        (await ListAsync(AdminClient, $"?licenseId={seed.LicenseId}")).Length.ShouldBe(3);

        await AdminClient.PostJsonAsync($"/api/alerts/{seed.Info}/read", new { });
        (await ListAsync(AdminClient, "?read=false")).Select(a => a.Id).ShouldBe([seed.Critical, seed.Warning]);
        (await ListAsync(AdminClient, "?read=true")).ShouldHaveSingleItem().Id.ShouldBe(seed.Info);
    }

    [Fact]
    public async Task The_history_lists_closed_alerts_with_the_reason()
    {
        var seed = await SeedAsync();

        var closed = (await ListAsync(AdminClient, "?status=closed")).ShouldHaveSingleItem();

        closed.Id.ShouldBe(seed.Closed);
        closed.CloseReason.ShouldBe(AlertCloseReason.Resolved);
        closed.ClosedAt.ShouldBe(Day2);
    }

    [Theory]
    [InlineData("?status=closed&read=false")]
    [InlineData("?severity=xyz")]
    [InlineData("?rule=xyz")]
    [InlineData("?status=all")]
    public async Task Unknown_filters_are_refused(string query) =>
        (await AdminClient.Get($"/api/alerts{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Marking_as_read_lowers_the_count_once_and_never_closes()
    {
        var seed = await SeedAsync();
        (await UnreadAsync(AdminClient)).ShouldBe(3);

        (await AdminClient.PostJsonAsync($"/api/alerts/{seed.Warning}/read", new { })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AdminClient.PostJsonAsync($"/api/alerts/{seed.Warning}/read", new { })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await UnreadAsync(AdminClient)).ShouldBe(2);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert_read")).ShouldBe(1);
        (await ListAsync(AdminClient)).Single(a => a.Id == seed.Warning).Read.ShouldBeTrue();
    }

    [Fact]
    public async Task Marking_a_missing_or_closed_alert_is_refused()
    {
        var seed = await SeedAsync();

        (await AdminClient.PostJsonAsync("/api/alerts/999999/read", new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.PostJsonAsync($"/api/alerts/{seed.Closed}/read", new { })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Read_all_marks_every_open_alert_and_closes_none()
    {
        var seed = await SeedAsync();
        await AdminClient.PostJsonAsync($"/api/alerts/{seed.Info}/read", new { });

        var first = await (await AdminClient.PostJsonAsync("/api/alerts/read-all", new { })).ReadAsync<ReadAllResult>();
        var second = await (await AdminClient.PostJsonAsync("/api/alerts/read-all", new { })).ReadAsync<ReadAllResult>();

        first!.Marked.ShouldBe(2);
        second!.Marked.ShouldBe(0);
        (await UnreadAsync(AdminClient)).ShouldBe(0);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert WHERE closed_at IS NULL")).ShouldBe(3);
    }

    [Fact]
    public async Task Each_admin_has_their_own_read_marks()
    {
        var seed = await SeedAsync();
        var other = Api.CreateClient("outro@spin", "Admin");

        await AdminClient.PostJsonAsync($"/api/alerts/{seed.Critical}/read", new { });

        (await UnreadAsync(AdminClient)).ShouldBe(2);
        (await UnreadAsync(other)).ShouldBe(3);
    }

    [Theory]
    [InlineData("GET", "/api/alerts")]
    [InlineData("GET", "/api/alerts/unread-count")]
    [InlineData("POST", "/api/alerts/1/read")]
    [InlineData("POST", "/api/alerts/read-all")]
    public async Task Viewers_see_no_alerts(string method, string url)
    {
        var response = method == "GET" ? await ViewerClient.Get(url) : await ViewerClient.PostJsonAsync(url, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
