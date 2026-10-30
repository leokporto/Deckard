using Deckard.Infrastructure.Data;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Shouldly;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>
/// Guarantees of 0002_licenses.sql that hold even outside the application (data-model.md).
/// </summary>
public sealed class LicenseSchemaTests(SqlServerFixture database) : IntegrationTest(database)
{
    private const string Now = "'2026-03-01T12:00:00+00:00'";

    [Fact]
    public async Task Grant_needs_exactly_one_target()
    {
        var licenseId = await Data.LicenseAsync("Freshworks", metric: "shared", quantity: null);
        var personId = await Data.ManualPersonAsync("Ana");
        var assetId = await Data.AssetAsync("NB-001");

        await ShouldViolate("ck_license_grant_one_target", () => Data.GrantAsync(licenseId, personId: personId, assetId: assetId));
        await ShouldViolate("ck_license_grant_one_target", () => Data.GrantAsync(licenseId));
    }

    [Fact]
    public async Task One_open_grant_per_license_and_target()
    {
        var licenseId = await Data.LicenseAsync("Advanced Installer", quantity: 2);
        var ana = await Data.ManualPersonAsync("Ana");
        var bruno = await Data.ManualPersonAsync("Bruno");
        var bitdefender = await Data.LicenseAsync("Bitdefender", metric: "per_device", quantity: 5);
        var notebook = await Data.AssetAsync("NB-001");

        await Data.GrantAsync(licenseId, personId: ana);
        await Data.GrantAsync(licenseId, personId: bruno);
        await ShouldViolate("ux_license_grant_open_person", () => Data.GrantAsync(licenseId, personId: ana), SqlErrors.UniqueIndex);

        await Data.GrantAsync(bitdefender, assetId: notebook);
        await ShouldViolate("ux_license_grant_open_asset", () => Data.GrantAsync(bitdefender, assetId: notebook), SqlErrors.UniqueIndex);
    }

    [Fact]
    public async Task License_shape_checks()
    {
        await ShouldViolate("ck_license_kind_fields", () => Data.ScalarAsync<int>(
            $"INSERT INTO license (kind, name, metric, source, created_at, updated_at) VALUES ('package', N'P', 'per_person', 'manual', {Now}, {Now}); SELECT 1"));
        await ShouldViolate("ck_license_included_needs_parent", () => Data.LicenseAsync("Visual Studio", billing: "included_in_package"));
        await ShouldViolate("ck_license_oem_metric", () => Data.LicenseAsync("Windows 11", metric: "per_person", origin: "oem"));
        await ShouldViolate("ck_license_source_entra", () => Data.ScalarAsync<int>(
            $"INSERT INTO license (kind, name, metric, source, created_at, updated_at) VALUES ('license', N'M365', 'per_person', 'entra', {Now}, {Now}); SELECT 1"));
    }

    [Fact]
    public async Task Sku_part_number_is_unique()
    {
        await Data.EntraLicenseAsync("SPB", Guid.NewGuid(), 10, "Microsoft 365 Business Premium");

        await ShouldViolate("ux_license_sku_part_number", () => Data.EntraLicenseAsync("SPB", Guid.NewGuid(), 5, "Outro"), SqlErrors.UniqueIndex);
    }

    [Fact]
    public async Task Existing_sync_runs_read_zero_in_the_new_counts()
    {
        var id = await Data.ScalarAsync<long>(
            $"INSERT INTO sync_run (started_at, finished_at, triggered_by, status) OUTPUT INSERTED.id VALUES ({Now}, {Now}, N'admin@spin', 'succeeded')");

        var total = await Data.ScalarAsync<int>(
            "SELECT licenses_created + licenses_updated + licenses_deactivated + grants_opened + grants_closed FROM sync_run WHERE id = @Id",
            new { Id = id });
        total.ShouldBe(0);
    }

    private static async Task ShouldViolate<T>(string constraint, Func<Task<T>> action, int? number = null)
    {
        var error = await Should.ThrowAsync<SqlException>(action);
        if (number is not null)
        {
            error.Number.ShouldBe(number.Value);
        }

        SqlErrors.TryGetConstraintName(error.Message).ShouldBe(constraint);
    }
}
