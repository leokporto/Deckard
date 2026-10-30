using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Assets;

/// <summary>
/// Retiring or losing an asset ends its license grants in the same transaction (research R7, FR-024,
/// FR-026, SC-008). "Today" is 2026-03-15 in São Paulo.
/// </summary>
public sealed class AssetLicenseClosingTests(SqlServerFixture database) : IntegrationTest(database)
{
    private long notebook;
    private long oem;
    private long antivirus;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        notebook = await Data.AssetAsync("NB-001");
        oem = (await AdminClient.CreateAsync(License(name: "Windows 11 Pro OEM", metric: LicenseMetric.PerDevice, quantity: 1, origin: LicenseOrigin.Oem))).Id;
        antivirus = (await AdminClient.CreateAsync(License(name: "Bitdefender", metric: LicenseMetric.PerDevice, quantity: 10, origin: LicenseOrigin.Subscription))).Id;
        await AdminClient.GrantOkAsync(oem, ToAsset(notebook, start: new DateOnly(2026, 1, 10)));
        await AdminClient.GrantOkAsync(antivirus, ToAsset(notebook, start: new DateOnly(2026, 1, 10)));
    }

    private Task<HttpResponseMessage> ChangeStatusAsync(AssetStatus status, DateOnly? date = null) =>
        AdminClient.PostJsonAsync($"/api/assets/{notebook}/status", new ChangeStatusRequest(status, date, null));

    private Task<IReadOnlyList<string>> GrantsAsync() =>
        Data.QueryAsync<string>(
            """
            SELECT CONCAT(license_id, '|', start_date, '|', COALESCE(CONVERT(varchar(10), end_date), 'open'), '|', COALESCE(end_reason, '-'))
            FROM license_grant WHERE asset_id = @Id ORDER BY license_id
            """,
            new { Id = notebook });

    [Theory]
    [InlineData(AssetStatus.Retired, "asset_retired")]
    [InlineData(AssetStatus.Lost, "asset_lost")]
    public async Task Status_change_ends_the_grants_and_deactivates_the_oem(AssetStatus status, string reason)
    {
        (await ChangeStatusAsync(status, new DateOnly(2026, 3, 1))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await GrantsAsync()).ShouldBe([$"{oem}|2026-01-10|2026-03-01|{reason}", $"{antivirus}|2026-01-10|2026-03-01|{reason}"]);
        (await AdminClient.DetailAsync(oem)).IsActive.ShouldBeFalse();

        var freed = await AdminClient.DetailAsync(antivirus);
        freed.IsActive.ShouldBeTrue();
        freed.Usage.Available.ShouldBe(10);
    }

    [Fact]
    public async Task Return_to_lost_ends_the_grants()
    {
        var ana = await Data.EntraPersonAsync("Ana");
        await Data.ScalarAsync<int>("UPDATE asset SET status = 'in_use' WHERE id = @Id; SELECT 1", new { Id = notebook });
        await Data.OpenAssignmentAsync(notebook, ana, new DateOnly(2026, 1, 5));

        (await AdminClient.PostJsonAsync($"/api/assets/{notebook}/return", new ReturnRequest(AssetStatus.Lost, null, null))).StatusCode
            .ShouldBe(HttpStatusCode.OK);

        (await GrantsAsync()).ShouldAllBe(g => g.EndsWith("|2026-03-15|asset_lost"));
        (await AdminClient.DetailAsync(oem)).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Repair_keeps_the_grants_open()
    {
        (await ChangeStatusAsync(AssetStatus.InRepair)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await GrantsAsync()).ShouldAllBe(g => g.EndsWith("|open|-"));
        (await AdminClient.DetailAsync(oem)).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Effective_date_before_a_grant_start_ends_it_on_its_start()
    {
        (await ChangeStatusAsync(AssetStatus.Retired, new DateOnly(2026, 1, 1))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await GrantsAsync()).ShouldAllBe(g => g.EndsWith("|2026-01-10|2026-01-10|asset_retired"));
    }

    [Fact]
    public async Task Failure_after_ending_the_grants_applies_nothing()
    {
        // Forces the status-change insert, which runs after the grants are ended, to fail.
        await Data.ScalarAsync<int>(
            "EXEC('CREATE TRIGGER tr_test_fail ON asset_status_change AFTER INSERT AS THROW 50000, ''forced'', 1;'); SELECT 1");
        try
        {
            (await ChangeStatusAsync(AssetStatus.Retired)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        }
        finally
        {
            await Data.ScalarAsync<int>("DROP TRIGGER tr_test_fail; SELECT 1");
        }

        (await GrantsAsync()).ShouldAllBe(g => g.EndsWith("|open|-"));
        (await AdminClient.DetailAsync(oem)).IsActive.ShouldBeTrue();
        (await Data.ScalarAsync<string>("SELECT status FROM asset WHERE id = @Id", new { Id = notebook })).ShouldBe("in_stock");
    }
}
