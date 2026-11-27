using System.Net;
using Deckard.Core.Sync;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Offboarding;
using Deckard.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Deckard.IntegrationTests.Alerts;

/// <summary>Irregular use and incomplete departures (US4) against the real schema.</summary>
public sealed class UsageAlertsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly OffboardedOn = new(2026, 2, 28);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task EvaluateAsync() => Api.Services.GetRequiredService<AlertEvaluator>().EvaluateAsync(Ct);

    private sealed record AlertRow(string Rule, string DedupKey, long? LicenseId, long? PersonId, long? AssetId, DateTimeOffset? ClosedAt, string? CloseReason, string Payload);

    private Task<IReadOnlyList<AlertRow>> AlertsAsync(string? rule = null) =>
        Data.QueryAsync<AlertRow>(
            """
            SELECT [rule], dedup_key, license_id, person_id, asset_id, closed_at, close_reason, payload
            FROM alert WHERE (@Rule IS NULL OR [rule] = @Rule) ORDER BY id
            """,
            new { Rule = rule });

    private async Task<IReadOnlyList<AlertRow>> OpenAsync(string? rule = null) =>
        (await AlertsAsync(rule)).Where(a => a.ClosedAt is null).ToList();

    [Fact]
    public async Task Each_situation_raises_exactly_one_alert()
    {
        var office = await Data.LicenseAsync("Office", quantity: 2);
        foreach (var name in new[] { "Ana", "Bruno", "Carla" })
        {
            await Data.GrantAsync(office, personId: await Data.EntraPersonAsync(name));
        }

        var holder = await Data.EntraPersonAsync("Tiago", accountEnabled: false);
        var server = await Data.ServerAsync("SRV-PROD", environment: "production");
        var vs = await Data.LicenseAsync("Visual Studio", metric: "per_device", devTestOnly: true, holderPersonId: holder);
        await Data.GrantAsync(vs, assetId: server);

        var davi = await Data.EntraPersonAsync("Davi", accountEnabled: false);
        var notebook = await Data.AssetAsync("NB-012", status: "in_use");
        await Data.OpenAssignmentAsync(notebook, davi, new DateOnly(2026, 1, 10));

        var elisa = await Data.EntraPersonAsync("Elisa");
        await Data.OffboardedPersonAsync(elisa, OffboardedOn);
        var erp = await Data.AccessSystemAsync("ERP");
        await Data.AccessGrantAsync(erp, elisa, "elisa.erp");

        await EvaluateAsync();

        var open = await OpenAsync();
        open.Select(a => a.Rule).Order().ShouldBe(
            ["dev_test_in_production", "disabled_account_with_items", "holder_inactive", "offboarded_with_items", "over_allocated"]);
        open.Single(a => a.Rule == "over_allocated").LicenseId.ShouldBe(office);
        open.Single(a => a.Rule == "holder_inactive").PersonId.ShouldBe(holder);
        var devTest = open.Single(a => a.Rule == "dev_test_in_production");
        devTest.LicenseId.ShouldBe(vs);
        devTest.AssetId.ShouldBe(server);
        var disabled = open.Single(a => a.Rule == "disabled_account_with_items");
        disabled.PersonId.ShouldBe(davi);
        disabled.Payload.ShouldContain($$"""{"kind":"asset","id":{{notebook}},"name":"NB-012"}""");
        open.Single(a => a.Rule == "offboarded_with_items").Payload.ShouldContain("ERP · elisa.erp");
    }

    [Fact]
    public async Task Transferring_the_holder_closes_the_holder_alert()
    {
        var holder = await Data.EntraPersonAsync("Tiago", accountEnabled: false);
        var other = await Data.EntraPersonAsync("Úrsula");
        var vs = await Data.LicenseAsync("Visual Studio", holderPersonId: holder);
        await EvaluateAsync();
        (await OpenAsync("holder_inactive")).ShouldHaveSingleItem();

        await Data.ScalarAsync<int>("UPDATE license SET holder_person_id = @Other WHERE id = @Id; SELECT 1", new { Other = other, Id = vs });
        await EvaluateAsync();

        (await AlertsAsync("holder_inactive")).ShouldHaveSingleItem().CloseReason.ShouldBe("resolved");
    }

    [Fact]
    public async Task Starting_the_offboarding_closes_the_disabled_account_alert()
    {
        var davi = await Data.EntraPersonAsync("Davi", accountEnabled: false);
        var notebook = await Data.AssetAsync("NB-012", status: "in_use");
        await Data.OpenAssignmentAsync(notebook, davi, new DateOnly(2026, 1, 10));
        await EvaluateAsync();
        (await OpenAsync("disabled_account_with_items")).ShouldHaveSingleItem();

        await AdminClient.OpenOkAsync(davi);
        await EvaluateAsync();

        (await AlertsAsync("disabled_account_with_items")).ShouldHaveSingleItem().CloseReason.ShouldBe("resolved");
    }

    [Fact]
    public async Task An_offboarded_and_disabled_person_raises_only_the_offboarded_alert()
    {
        var davi = await Data.EntraPersonAsync("Davi", accountEnabled: false);
        await Data.OffboardedPersonAsync(davi, OffboardedOn);
        var notebook = await Data.AssetAsync("NB-012", status: "in_use");
        await Data.OpenAssignmentAsync(notebook, davi, new DateOnly(2026, 1, 10));

        await EvaluateAsync();

        (await OpenAsync()).ShouldHaveSingleItem().Rule.ShouldBe("offboarded_with_items");
    }

    [Fact]
    public async Task Microsoft_365_reopened_by_the_sync_for_an_offboarded_person_raises_and_closes_the_alert()
    {
        var joaoId = Guid.NewGuid();
        var skuId = Guid.NewGuid();
        Api.Directory.ListSubscribedSkusAsync(Ct).ReturnsForAnyArgs([new EntraSku(skuId, "SPB", 10)]);
        Api.Directory.ListMemberUsersAsync(Ct).ReturnsForAnyArgs(
            [new EntraUser(joaoId, "João", "joao@spin.com", "joao@spin.com", null, null, true, HasLicense: true, [skuId])]);
        (await AdminClient.PostJsonAsync("/api/sync/entra", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var joao = await Data.ScalarAsync<long>("SELECT id FROM person WHERE entra_object_id = @Id", new { Id = joaoId });
        await Data.OffboardedPersonAsync(joao, OffboardedOn);

        await EvaluateAsync();
        var alert = (await OpenAsync("offboarded_with_items")).ShouldHaveSingleItem();
        alert.Payload.ShouldContain("\"fromEntra\":true");

        Api.Directory.ListMemberUsersAsync(Ct).ReturnsForAnyArgs(
            [new EntraUser(joaoId, "João", "joao@spin.com", "joao@spin.com", null, null, true, HasLicense: true, [])]);
        Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(5);
        await AdminClient.PostJsonAsync("/api/sync/entra", new { });
        await EvaluateAsync();

        (await AlertsAsync("offboarded_with_items")).ShouldHaveSingleItem().CloseReason.ShouldBe("resolved");
    }

    [Fact]
    public async Task A_virtual_server_covered_by_its_host_raises_nothing_of_its_own()
    {
        var host = await Data.ServerAsync("SRV-HOST", cpuCores: 16, environment: "production");
        await Data.ServerAsync("VM-01", type: "virtual_server", hostAssetId: host, environment: "production");
        var datacenter = await Data.LicenseAsync("Windows Server Datacenter", metric: "per_core", quantity: 16, devTestOnly: true);
        await Data.GrantAsync(datacenter, assetId: host, units: 16);

        await EvaluateAsync();

        (await OpenAsync("dev_test_in_production")).ShouldHaveSingleItem().AssetId.ShouldBe(host);
    }

    [Fact]
    public async Task Shared_licenses_raise_neither_over_allocation_nor_unassigned_seats()
    {
        var shared = await Data.LicenseAsync("Adobe compartilhada", metric: "shared", quantity: 1, billing: "per_seat", nextBillingDate: new DateOnly(2026, 3, 20));
        foreach (var name in new[] { "Ana", "Bruno", "Carla" })
        {
            await Data.GrantAsync(shared, personId: await Data.EntraPersonAsync(name));
        }

        await EvaluateAsync();

        // The billing renewal in 5 days is a legitimate alert; only these two rules must stay silent.
        (await OpenAsync("over_allocated")).ShouldBeEmpty();
        (await OpenAsync("seats_unassigned")).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_evaluation_changes_nothing_but_alerts()
    {
        var office = await Data.LicenseAsync("Office", quantity: 1);
        var davi = await Data.EntraPersonAsync("Davi", accountEnabled: false);
        await Data.GrantAsync(office, personId: davi);
        await Data.GrantAsync(office, personId: await Data.EntraPersonAsync("Ana"));
        var notebook = await Data.AssetAsync("NB-012", status: "in_use");
        await Data.OpenAssignmentAsync(notebook, davi, new DateOnly(2026, 1, 10));
        await Data.AccessGrantAsync(await Data.AccessSystemAsync("ERP"), davi, "davi");
        const string snapshot = """
            SELECT CONCAT(
                (SELECT COUNT(*) FROM asset_assignment), '|', (SELECT COUNT(*) FROM asset_assignment WHERE end_date IS NULL), '|',
                (SELECT COUNT(*) FROM license_grant), '|', (SELECT COUNT(*) FROM license_grant WHERE end_date IS NULL), '|',
                (SELECT COUNT(*) FROM access_grant), '|', (SELECT COUNT(*) FROM access_grant WHERE end_date IS NULL), '|',
                (SELECT COUNT(*) FROM offboarding), '|', (SELECT COUNT(*) FROM offboarding_task), '|',
                (SELECT SUM(COALESCE(quantity, 0)) FROM license), '|', (SELECT SUM(CAST(is_active AS int)) FROM license), '|',
                (SELECT MAX(updated_at) FROM license), '|', (SELECT MAX(updated_at) FROM person), '|', (SELECT MAX(updated_at) FROM asset))
            """;
        var before = await Data.ScalarAsync<string>(snapshot);

        await EvaluateAsync();

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert")).ShouldBeGreaterThan(0);
        (await Data.ScalarAsync<string>(snapshot)).ShouldBe(before);
    }
}
