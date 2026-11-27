using Deckard.IntegrationTests.Infrastructure;
using Deckard.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Deckard.IntegrationTests.Alerts;

/// <summary>Renewal and unassigned-seat alerts against the real data and a moving clock (US3, SC-002).</summary>
public sealed class RenewalAlertsTests(SqlServerFixture database) : IntegrationTest(database)
{
    // The factory's clock: 2026-03-15 09:00 in São Paulo.
    private static readonly DateOnly Today = new(2026, 3, 15);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task EvaluateAsync() => Api.Services.GetRequiredService<AlertEvaluator>().EvaluateAsync(Ct);

    private sealed record AlertRow(long Id, string Rule, long? LicenseId, int? Band, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt, string? CloseReason, string Payload);

    private Task<IReadOnlyList<AlertRow>> AlertsAsync(string rule) =>
        Data.QueryAsync<AlertRow>(
            "SELECT id, [rule], license_id, band, opened_at, closed_at, close_reason, payload FROM alert WHERE [rule] = @Rule ORDER BY id",
            new { Rule = rule });

    [Fact]
    public async Task A_license_goes_through_the_three_bands_on_the_days_they_change()
    {
        var start = Api.Time.UtcNow;
        var licenseId = await Data.LicenseAsync("Antivírus", endDate: Today.AddDays(61));

        for (var day = 0; day <= 61; day++)
        {
            Api.Time.UtcNow = start.AddDays(day);
            await EvaluateAsync();
        }

        var alerts = await AlertsAsync("license_end");
        alerts.Select(a => a.Band).ShouldBe([60, 30, 7]);
        alerts.ShouldAllBe(a => a.LicenseId == licenseId);
        alerts[0].OpenedAt.ShouldBe(start.AddDays(1));
        alerts[0].ClosedAt.ShouldBe(start.AddDays(31));
        alerts[0].CloseReason.ShouldBe("band_changed");
        alerts[1].OpenedAt.ShouldBe(start.AddDays(31));
        alerts[1].ClosedAt.ShouldBe(start.AddDays(54));
        alerts[1].CloseReason.ShouldBe("band_changed");
        alerts[2].ClosedAt.ShouldBeNull();
    }

    [Fact]
    public async Task A_read_alert_stays_read_in_its_band_and_the_next_band_is_unread()
    {
        var start = Api.Time.UtcNow;
        await Data.LicenseAsync("Antivírus", endDate: Today.AddDays(40));
        await EvaluateAsync();
        var first = (await AlertsAsync("license_end")).Single();
        await AdminClient.PostJsonAsync($"/api/alerts/{first.Id}/read", new { });

        Api.Time.UtcNow = start.AddDays(5);
        await EvaluateAsync();
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert_read WHERE alert_id = @Id", new { first.Id })).ShouldBe(1);

        Api.Time.UtcNow = start.AddDays(10);
        await EvaluateAsync();
        var second = (await AlertsAsync("license_end")).Last();
        second.Band.ShouldBe(30);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert_read WHERE alert_id = @Id", new { second.Id })).ShouldBe(0);
    }

    [Fact]
    public async Task A_package_alert_lists_the_children_that_inherit_and_they_get_no_alert()
    {
        var packageId = await Data.PackageAsync("Benefícios Parceiro", endDate: Today.AddDays(30));
        var e3 = await Data.LicenseAsync("Microsoft 365 E3", quantity: 5, billing: "included_in_package", parentId: packageId);
        var visio = await Data.LicenseAsync("Visio", quantity: 2, billing: "included_in_package", parentId: packageId);
        await Data.LicenseAsync("Power BI", quantity: 2, billing: "included_in_package", parentId: packageId, endDate: Today.AddYears(1));
        var ana = await Data.EntraPersonAsync("Ana");
        var bruno = await Data.EntraPersonAsync("Bruno");
        await Data.GrantAsync(e3, personId: ana);
        await Data.GrantAsync(e3, personId: bruno);

        await EvaluateAsync();

        var alert = (await AlertsAsync("license_end")).ShouldHaveSingleItem();
        alert.LicenseId.ShouldBe(packageId);
        alert.Payload.ShouldContain($$"""{"licenseId":{{e3}},"name":"Microsoft 365 E3","openGrants":2}""");
        alert.Payload.ShouldContain($$"""{"licenseId":{{visio}},"name":"Visio","openGrants":0}""");
        alert.Payload.ShouldNotContain("Power BI");
    }

    [Fact]
    public async Task Renewing_or_changing_the_date_closes_the_alert()
    {
        var licenseId = await Data.LicenseAsync("Antivírus", endDate: Today.AddDays(20));
        await EvaluateAsync();

        await Data.ScalarAsync<int>("UPDATE license SET end_date = @End WHERE id = @Id; SELECT 1", new { End = Today.AddDays(25), Id = licenseId });
        await EvaluateAsync();
        var afterNewDate = await AlertsAsync("license_end");
        afterNewDate.Count.ShouldBe(2);
        afterNewDate[0].CloseReason.ShouldBe("resolved");
        afterNewDate[1].ClosedAt.ShouldBeNull();

        await Data.ScalarAsync<int>("UPDATE license SET end_date = @End WHERE id = @Id; SELECT 1", new { End = Today.AddYears(1), Id = licenseId });
        await EvaluateAsync();
        (await AlertsAsync("license_end")).ShouldAllBe(a => a.ClosedAt != null);
    }

    [Fact]
    public async Task A_deactivated_license_loses_its_alert()
    {
        var licenseId = await Data.LicenseAsync("Antivírus", endDate: Today.AddDays(20));
        await EvaluateAsync();

        await Data.ScalarAsync<int>("UPDATE license SET is_active = 0 WHERE id = @Id; SELECT 1", new { Id = licenseId });
        await EvaluateAsync();

        (await AlertsAsync("license_end")).ShouldHaveSingleItem().CloseReason.ShouldBe("resolved");
    }

    [Fact]
    public async Task Unassigned_paid_seats_close_once_the_quantity_is_reduced()
    {
        var licenseId = await Data.LicenseAsync("Claude Team", quantity: 5, billing: "per_seat", nextBillingDate: Today.AddDays(20));
        foreach (var name in new[] { "Ana", "Bruno", "Carla" })
        {
            await Data.GrantAsync(licenseId, personId: await Data.EntraPersonAsync(name));
        }

        await EvaluateAsync();
        var alert = (await AlertsAsync("seats_unassigned")).ShouldHaveSingleItem();
        alert.Payload.ShouldContain("\"unassignedSeats\":2");
        alert.Payload.ShouldContain($"\"nextBillingDate\":\"{Today.AddDays(20):yyyy-MM-dd}\"");

        await Data.ScalarAsync<int>("UPDATE license SET quantity = 3 WHERE id = @Id; SELECT 1", new { Id = licenseId });
        await EvaluateAsync();

        (await AlertsAsync("seats_unassigned")).ShouldHaveSingleItem().CloseReason.ShouldBe("resolved");
    }
}
