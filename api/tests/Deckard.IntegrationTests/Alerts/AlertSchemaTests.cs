using Deckard.Infrastructure.Data;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Shouldly;

namespace Deckard.IntegrationTests.Alerts;

/// <summary>Constraints and indexes of 0004_alerts.sql (data-model "Tabela alert", "Tabela alert_read").</summary>
public sealed class AlertSchemaTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly Target = new(2026, 4, 14);

    private static async Task ShouldViolate(Func<Task> insert, string constraint)
    {
        var error = await Should.ThrowAsync<SqlException>(insert);
        SqlErrors.TryGetConstraintName(error.Message).ShouldBe(constraint);
    }

    [Fact]
    public async Task Only_one_open_alert_per_key()
    {
        await Data.AlertAsync("over_allocated", "warning", "over_allocated:license/1:-");

        await ShouldViolate(() => Data.AlertAsync("over_allocated", "warning", "over_allocated:license/1:-"), "ux_alert_open_key");
    }

    [Fact]
    public async Task A_closed_alert_does_not_block_a_new_open_one_with_the_same_key()
    {
        await Data.AlertAsync(
            "over_allocated", "warning", "over_allocated:license/1:-",
            closedAt: new DateTimeOffset(2026, 3, 2, 12, 0, 0, TimeSpan.Zero), closeReason: "resolved");

        await Data.AlertAsync("over_allocated", "warning", "over_allocated:license/1:-");

        (await Data.ScalarAsync<int>("SELECT COUNT(*) FROM alert")).ShouldBe(2);
    }

    [Fact]
    public async Task Renewal_alerts_need_band_target_date_and_license()
    {
        var licenseId = await Data.LicenseAsync("L");

        await ShouldViolate(
            () => Data.AlertAsync("license_end", "warning", "k1", licenseId: licenseId, targetDate: Target),
            "ck_alert_renewal");
        await ShouldViolate(
            () => Data.AlertAsync("license_end", "warning", "k2", licenseId: licenseId, band: 30),
            "ck_alert_renewal");
        await ShouldViolate(() => Data.AlertAsync("over_allocated", "warning", "k3", band: 30), "ck_alert_renewal");

        await Data.AlertAsync("license_end", "warning", "k4", licenseId: licenseId, band: 30, targetDate: Target);
    }

    [Fact]
    public async Task Closing_needs_a_reason_and_band_changed_is_only_for_renewal()
    {
        var closed = new DateTimeOffset(2026, 3, 2, 12, 0, 0, TimeSpan.Zero);

        await ShouldViolate(() => Data.AlertAsync("over_allocated", "warning", "k1", closedAt: closed), "ck_alert_closed");
        await ShouldViolate(
            () => Data.AlertAsync("over_allocated", "warning", "k2", closedAt: closed, closeReason: "band_changed"),
            "ck_alert_band_changed");
    }

    [Fact]
    public async Task Payload_must_be_json_and_band_must_be_60_30_or_7()
    {
        var licenseId = await Data.LicenseAsync("L");

        await ShouldViolate(() => Data.AlertAsync("sync_failed", "warning", "k1", payloadJson: "não é json"), "ck_alert_payload");
        await ShouldViolate(
            () => Data.AlertAsync("license_end", "warning", "k2", licenseId: licenseId, band: 15, targetDate: Target),
            "ck_alert_band");
    }

    [Fact]
    public async Task A_user_reads_an_alert_once()
    {
        var alertId = await Data.AlertAsync("sync_failed", "warning", "sync_failed:system:-");
        const string read = "INSERT INTO alert_read (alert_id, username, read_at) VALUES (@Id, N'admin@spin', SYSDATETIMEOFFSET())";

        await Data.ScalarAsync<int>(read + "; SELECT 1", new { Id = alertId });

        await ShouldViolate(() => Data.ScalarAsync<int>(read + "; SELECT 1", new { Id = alertId }), "pk_alert_read");
    }
}
