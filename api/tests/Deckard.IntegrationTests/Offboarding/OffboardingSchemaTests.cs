using Deckard.Infrastructure.Data;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>
/// Guarantees of 0003_access_offboarding.sql that hold even outside the application (data-model.md).
/// </summary>
public sealed class OffboardingSchemaTests(SqlServerFixture database) : IntegrationTest(database)
{
    private const string Now = "'2026-03-01T12:00:00+00:00'";

    [Fact]
    public async Task One_open_access_per_person_and_system()
    {
        var erp = await Data.AccessSystemAsync("ERP");
        var ana = await Data.ManualPersonAsync("Ana");
        var bruno = await Data.ManualPersonAsync("Bruno");

        await Data.AccessGrantAsync(erp, ana, "ana");
        await Data.AccessGrantAsync(erp, bruno, "bruno");

        await ShouldViolate("ux_access_grant_open", () => Data.AccessGrantAsync(erp, ana, "ana2"), SqlErrors.UniqueIndex);
    }

    [Fact]
    public async Task System_name_is_unique_ignoring_case_and_spaces()
    {
        await Data.AccessSystemAsync("ERP");

        await ShouldViolate("ux_access_system_name_key", () => Data.AccessSystemAsync(" erp "), SqlErrors.UniqueConstraint);
    }

    [Fact]
    public async Task One_open_and_one_current_completed_offboarding_per_person()
    {
        var ana = await Data.ManualPersonAsync("Ana");

        await OpenAsync(ana);
        await ShouldViolate("ux_offboarding_open", () => OpenAsync(ana), SqlErrors.UniqueIndex);

        var bruno = await Data.ManualPersonAsync("Bruno");
        var first = await Data.OffboardedPersonAsync(bruno, new DateOnly(2026, 2, 1));
        await ShouldViolate("ux_offboarding_offboarded", () => Data.OffboardedPersonAsync(bruno, new DateOnly(2026, 2, 2)), SqlErrors.UniqueIndex);

        await Data.ScalarAsync<int>(
            $"UPDATE offboarding SET reinstated_by = N'admin@spin', reinstated_at = {Now} WHERE id = @Id; SELECT 1", new { Id = first });
        (await Data.OffboardedPersonAsync(bruno, new DateOnly(2026, 2, 3))).ShouldBeGreaterThan(first);
    }

    [Fact]
    public async Task Task_references_exactly_one_item_matching_its_kind()
    {
        var (offboardingId, licenseId, accessId) = await SeedAsync();

        await ShouldViolate("ck_offboarding_task_one_ref", () => InsertTaskAsync(offboardingId, "transfer_holder", licenseId: licenseId, accessGrantId: accessId));
        await ShouldViolate("ck_offboarding_task_one_ref", () => InsertTaskAsync(offboardingId, "transfer_holder"));
        await ShouldViolate("ck_offboarding_task_kind_ref", () => InsertTaskAsync(offboardingId, "collect_asset", licenseId: licenseId));
        await ShouldViolate("ck_offboarding_task_due_date", () => InsertTaskAsync(offboardingId, "transfer_holder", licenseId: licenseId, dueDate: "'2026-04-01'"));
    }

    [Fact]
    public async Task Not_applicable_needs_a_justification_and_resolution_needs_author_and_moment()
    {
        var (offboardingId, licenseId, _) = await SeedAsync();

        await ShouldViolate("ck_offboarding_task_justification", () => InsertTaskAsync(
            offboardingId, "transfer_holder", licenseId: licenseId, status: "not_applicable", resolved: true));
        await ShouldViolate("ck_offboarding_task_justification", () => InsertTaskAsync(
            offboardingId, "transfer_holder", licenseId: licenseId, status: "not_applicable", justification: "N'   '", resolved: true));
        await ShouldViolate("ck_offboarding_task_resolved", () => InsertTaskAsync(
            offboardingId, "transfer_holder", licenseId: licenseId, status: "done"));
    }

    [Fact]
    public async Task One_task_per_item_and_kind()
    {
        var (offboardingId, licenseId, accessId) = await SeedAsync();

        await InsertTaskAsync(offboardingId, "transfer_holder", licenseId: licenseId);
        await ShouldViolate("ux_offboarding_task_license", () => InsertTaskAsync(offboardingId, "transfer_holder", licenseId: licenseId), SqlErrors.UniqueIndex);

        await InsertTaskAsync(offboardingId, "revoke_access", accessGrantId: accessId);
        await ShouldViolate("ux_offboarding_task_access_grant", () => InsertTaskAsync(offboardingId, "revoke_access", accessGrantId: accessId), SqlErrors.UniqueIndex);
    }

    [Fact]
    public async Task Offboarding_is_an_accepted_end_reason_for_assets_and_licenses()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        var notebook = await Data.AssetAsync("NB-001");
        var licenseId = await Data.LicenseAsync("Claude Team");
        var grantId = await Data.GrantAsync(licenseId, personId: ana);

        await Data.ScalarAsync<int>(
            $"""
            INSERT INTO asset_assignment (asset_id, person_id, start_date, end_date, end_reason, created_by, created_at, closed_by, closed_at)
            VALUES (@AssetId, @PersonId, '2026-01-01', '2026-02-01', 'offboarding', N'admin@spin', {Now}, N'admin@spin', {Now});
            UPDATE license_grant SET end_date = '2026-02-01', end_reason = 'offboarding', closed_by = N'admin@spin', closed_at = {Now} WHERE id = @GrantId;
            SELECT 1
            """,
            new { AssetId = notebook, PersonId = ana, GrantId = grantId });

        (await Data.ScalarAsync<string>("SELECT end_reason FROM license_grant WHERE id = @Id", new { Id = grantId })).ShouldBe("offboarding");
    }

    private Task<int> OpenAsync(long personId) => Data.ScalarAsync<int>(
        $"INSERT INTO offboarding (person_id, status, opened_by, opened_at, checklist_generated_at) VALUES (@PersonId, 'open', N'admin@spin', {Now}, {Now}); SELECT 1",
        new { PersonId = personId });

    private async Task<(long OffboardingId, long LicenseId, long AccessId)> SeedAsync()
    {
        var ana = await Data.ManualPersonAsync("Ana");
        await OpenAsync(ana);
        var offboardingId = await Data.ScalarAsync<long>("SELECT id FROM offboarding WHERE person_id = @Id", new { Id = ana });
        var licenseId = await Data.LicenseAsync("Visual Studio", holderPersonId: ana);
        var accessId = await Data.AccessGrantAsync(await Data.AccessSystemAsync("ERP"), ana, "ana");
        return (offboardingId, licenseId, accessId);
    }

    // Values are fixed SQL literals written by the test itself, never user input.
    private Task<int> InsertTaskAsync(
        long offboardingId, string kind, long? licenseId = null, long? accessGrantId = null, string dueDate = "NULL",
        string status = "pending", string justification = "NULL", bool resolved = false) =>
        Data.ScalarAsync<int>(
            $"""
            INSERT INTO offboarding_task (offboarding_id, kind, license_id, access_grant_id, due_date, status, justification, resolved_by, resolved_at, created_at)
            VALUES (@OffboardingId, @Kind, @LicenseId, @AccessGrantId, {dueDate}, @Status, {justification},
                    {(resolved ? "N'admin@spin'" : "NULL")}, {(resolved ? Now : "NULL")}, {Now});
            SELECT 1
            """,
            new { OffboardingId = offboardingId, Kind = kind, LicenseId = licenseId, AccessGrantId = accessGrantId, Status = status });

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
