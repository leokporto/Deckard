using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.Core.Sync;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using static Deckard.IntegrationTests.Licenses.LicenseRequests;

namespace Deckard.IntegrationTests.Sync;

/// <summary>
/// Microsoft 365 plans mirrored by the Entra ID sync (US2, research R8, R9). "Today" is 2026-03-15.
/// </summary>
public sealed class M365SyncTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly Guid AnaId = Guid.NewGuid();
    private static readonly Guid BrunoId = Guid.NewGuid();
    private static readonly Guid SpbId = Guid.NewGuid();
    private static readonly Guid BasicId = Guid.NewGuid();
    private static readonly EntraSku Spb = new(SpbId, "SPB", 10);
    private static readonly EntraSku Basic = new(BasicId, "O365_BUSINESS_ESSENTIALS", 5);

    private static EntraUser Ana(params Guid[] skus) =>
        new(AnaId, "Ana", "ana@spin.com", "ana@spin.com", "Analista", "TI", true, HasLicense: true, skus);

    private static EntraUser Bruno(params Guid[] skus) =>
        new(BrunoId, "Bruno", "bruno@spin.com", "bruno@spin.com", null, null, true, HasLicense: true, skus);

    private void DirectoryReturns(EntraSku[] skus, params EntraUser[] users)
    {
        Api.Directory.ListMemberUsersAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs(users);
        Api.Directory.ListSubscribedSkusAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs(skus);
    }

    private Task<SyncRunResponse> SyncAsync() =>
        AdminClient.PostJsonAsync("/api/sync/entra", new { }).ShouldBeAsync<SyncRunResponse>(HttpStatusCode.OK);

    private async Task<LicenseDetail> LicenseAsync(string skuPartNumber)
    {
        var id = await Data.ScalarAsync<long>("SELECT id FROM license WHERE sku_part_number = @Sku", new { Sku = skuPartNumber });
        return await AdminClient.DetailAsync(id);
    }

    [Fact]
    public async Task First_run_creates_licenses_and_grants()
    {
        DirectoryReturns([Spb, Basic], Ana(SpbId), Bruno(SpbId, BasicId));

        var run = await SyncAsync();

        run.LicensesCreated.ShouldBe(2);
        run.GrantsOpened.ShouldBe(3);
        var spb = await LicenseAsync("SPB");
        spb.Name.ShouldBe("Microsoft 365 Business Premium");
        spb.Vendor.ShouldBe("Microsoft");
        spb.Source.ShouldBe(LicenseSource.Entra);
        spb.Origin.ShouldBe(LicenseOrigin.Subscription);
        spb.Metric.ShouldBe(LicenseMetric.PerPerson);
        spb.Billing.ShouldBe(LicenseBilling.PerSeat);
        spb.Quantity.ShouldBe(10);
        spb.Usage.Consumed.ShouldBe(2);
        spb.OpenGrants.ShouldAllBe(g => g.Source == LicenseSource.Entra && g.StartDate == new DateOnly(2026, 3, 15) && g.CreatedBy == "admin@spin");
        (await Data.ScalarAsync<int>("SELECT grants_opened FROM sync_run")).ShouldBe(3);
    }

    [Fact]
    public async Task Manual_fields_survive_the_next_sync()
    {
        DirectoryReturns([Spb], Ana(SpbId));
        await SyncAsync();
        var package = await AdminClient.CreateAsync(Package());
        var spb = await LicenseAsync("SPB");
        await AdminClient.PutJsonAsync($"/api/licenses/{spb.Id}", ToUpdate(spb) with
        {
            ParentId = package.Id,
            Billing = LicenseBilling.IncludedInPackage,
            Cost = 99.90m,
            CostPeriod = CostPeriod.Monthly,
            NextBillingDate = new DateOnly(2026, 4, 1),
        }).ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        DirectoryReturns([Spb with { EnabledUnits = 12 }], Ana(SpbId));
        var run = await SyncAsync();

        run.LicensesUpdated.ShouldBe(1);
        var after = await LicenseAsync("SPB");
        after.Quantity.ShouldBe(12);
        after.ParentId.ShouldBe(package.Id);
        after.Billing.ShouldBe(LicenseBilling.IncludedInPackage);
        after.Cost.ShouldBe(99.90m);
        after.NextBillingDate.ShouldBe(new DateOnly(2026, 4, 1));
    }

    [Fact]
    public async Task Removed_assignment_ends_the_grant_with_sync()
    {
        DirectoryReturns([Spb], Ana(SpbId), Bruno(SpbId));
        await SyncAsync();

        DirectoryReturns([Spb], Ana(SpbId), Bruno());
        var run = await SyncAsync();

        run.GrantsClosed.ShouldBe(1);
        var spb = await LicenseAsync("SPB");
        spb.OpenGrants.Single().Target.Name.ShouldBe("Ana");
        var closed = spb.ClosedGrants.Single();
        closed.Target.Name.ShouldBe("Bruno");
        closed.EndReason.ShouldBe(GrantEndReason.Sync);
    }

    [Fact]
    public async Task Sku_gone_from_the_tenant_deactivates_the_license()
    {
        DirectoryReturns([Spb], Ana(SpbId));
        await SyncAsync();

        DirectoryReturns([], Ana());
        var run = await SyncAsync();

        run.LicensesDeactivated.ShouldBe(1);
        run.GrantsClosed.ShouldBe(1);
        var spb = await LicenseAsync("SPB");
        spb.IsActive.ShouldBeFalse();
        spb.OpenGrants.ShouldBeEmpty();
    }

    [Fact]
    public async Task Second_identical_run_changes_nothing()
    {
        DirectoryReturns([Spb, Basic], Ana(SpbId), Bruno(SpbId, BasicId));
        await SyncAsync();
        var licenses = await Data.QueryAsync<string>("SELECT CONCAT(id, '|', name, '|', quantity, '|', is_active, '|', updated_at) FROM license ORDER BY id");
        var grants = await Data.QueryAsync<string>("SELECT CONCAT(id, '|', end_date) FROM license_grant ORDER BY id");
        Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(5);

        var run = await SyncAsync();

        run.CreatedCount.ShouldBe(0);
        run.UpdatedCount.ShouldBe(0);
        run.DisabledCount.ShouldBe(0);
        run.LicensesCreated.ShouldBe(0);
        run.LicensesUpdated.ShouldBe(0);
        run.LicensesDeactivated.ShouldBe(0);
        run.GrantsOpened.ShouldBe(0);
        run.GrantsClosed.ShouldBe(0);
        (await Data.QueryAsync<string>("SELECT CONCAT(id, '|', name, '|', quantity, '|', is_active, '|', updated_at) FROM license ORDER BY id"))
            .ShouldBe(licenses);
        (await Data.QueryAsync<string>("SELECT CONCAT(id, '|', end_date) FROM license_grant ORDER BY id")).ShouldBe(grants);
    }

    [Fact]
    public async Task Failure_reading_the_plans_changes_neither_people_nor_licenses()
    {
        Api.Directory.ListMemberUsersAsync(TestContext.Current.CancellationToken).ReturnsForAnyArgs([Ana(SpbId)]);
        Api.Directory.ListSubscribedSkusAsync(TestContext.Current.CancellationToken)
            .ThrowsAsyncForAnyArgs(new HttpRequestException("Graph indisponível"));

        (await AdminClient.PostJsonAsync("/api/sync/entra", new { })).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM person")).ShouldBe(0);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM license")).ShouldBe(0);
        (await Data.ScalarAsync<string>("SELECT status FROM sync_run")).ShouldBe("failed");
    }

    [Fact]
    public async Task Failure_after_the_people_plan_rolls_everything_back()
    {
        // A license whose part number differs only in case is not matched by the planner, so inserting "SPB"
        // fails on ux_license_sku_part_number (case-insensitive) after the people were applied in the same
        // transaction.
        await Data.ScalarAsync<int>(
            """
            INSERT INTO license (kind, name, metric, quantity, source, sku_part_number, sku_id, created_at, updated_at)
            VALUES ('license', N'Conflito', 'per_person', 1, 'entra', 'spb', NEWID(), SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET());
            SELECT 1;
            """);
        DirectoryReturns([Spb], Ana(SpbId));

        (await AdminClient.PostJsonAsync("/api/sync/entra", new { })).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM person")).ShouldBe(0);
        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM license_grant")).ShouldBe(0);
        (await Data.ScalarAsync<string>("SELECT status FROM sync_run")).ShouldBe("failed");
    }

    [Fact]
    public async Task Entra_license_mirrored_fields_and_grants_are_read_only()
    {
        DirectoryReturns([Spb], Ana(SpbId));
        await SyncAsync();
        var spb = await LicenseAsync("SPB");
        var grant = spb.OpenGrants.Single();

        (await AdminClient.PutJsonAsync($"/api/licenses/{spb.Id}", ToUpdate(spb) with { Name = "Outro" }).ShouldConflictAsync())
            .ShouldBe(LicenseEditRules.EntraFieldsReadOnly);
        await AdminClient.PutJsonAsync($"/api/licenses/{spb.Id}", ToUpdate(spb) with { Quantity = 11 }).ShouldConflictAsync();
        await AdminClient.PutJsonAsync($"/api/licenses/{spb.Id}", ToUpdate(spb) with { Cost = 50m, CostPeriod = CostPeriod.Monthly })
            .ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

        (await AdminClient.PostJsonAsync($"/api/licenses/{spb.Id}/deactivate", new { }).ShouldConflictAsync())
            .ShouldBe(LicenseRules.EntraManagedBySync);
        (await AdminClient.GrantAsync(spb.Id, ToPerson(await Data.ManualPersonAsync("Carla"))).ShouldConflictAsync())
            .ShouldBe(LicenseRules.EntraManagedBySync);
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/end", new EndGrantRequest(null, null)).ShouldConflictAsync();
        await AdminClient.PostJsonAsync($"/api/license-grants/{grant.Id}/correction", new GrantCorrectionRequest("x")).ShouldConflictAsync();
    }
}
