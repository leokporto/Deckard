using Dapper;
using Deckard.Core.Access;
using Deckard.Core.Alerts;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.Core.Offboarding;
using Deckard.Core.People;
using Deckard.Core.Sync;
using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Options;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Deckard.IntegrationTests.Data;

/// <summary>
/// Proves the Dapper mapping (research R3) against the real schema before any store is written.
/// R3 fallback applied: Dapper sends enum parameters as their int value even with a type handler,
/// so enums travel as snake_case text through <see cref="EnumText"/>; DateOnly needs a type handler.
/// </summary>
public sealed class TypeMappingTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateTimeOffset Now = new(2026, 3, 15, 12, 0, 0, 123, TimeSpan.Zero);

    private SqlConnection Open()
    {
        DapperSetup.Configure();
        var connection = new SqlConnectionFactory(Microsoft.Extensions.Options.Options.Create(
            new DatabaseOptions { ConnectionString = Database.ConnectionString })).Create();
        connection.Open();
        return connection;
    }

    [Fact]
    public async Task Every_enum_value_round_trips_as_snake_case_text()
    {
        await using var connection = Open();

        await RoundTrip<PersonSource>(connection);
        await RoundTrip<AssetType>(connection);
        await RoundTrip<AssetStatus>(connection);
        await RoundTrip<ServerEnvironment>(connection);
        await RoundTrip<AssignmentEndReason>(connection);
        await RoundTrip<SyncStatus>(connection);

        EnumText.Of(AssetStatus.InStock).ShouldBe("in_stock");
        EnumText.Of(AssetType.PhysicalServer).ShouldBe("physical_server");
        EnumText.Of(AssignmentEndReason.Retroactive).ShouldBe("retroactive");
    }

    [Fact]
    public async Task Every_enum_value_is_accepted_by_the_schema_check_constraints()
    {
        await using var connection = Open();

        foreach (var type in Enum.GetValues<AssetType>())
        {
            await InsertAssetAsync(connection, $"T-{type}", type, AssetStatus.InStock);
        }

        foreach (var status in Enum.GetValues<AssetStatus>())
        {
            await InsertAssetAsync(connection, $"S-{status}", AssetType.Other, status);
        }

        foreach (var environment in Enum.GetValues<ServerEnvironment>())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO asset (asset_tag, type, status, environment, created_at, updated_at)
                VALUES (@Tag, @Type, @Status, @Environment, @Now, @Now)
                """,
                new
                {
                    Tag = $"E-{environment}",
                    Type = EnumText.Of(AssetType.PhysicalServer),
                    Status = EnumText.Of(AssetStatus.InStock),
                    Environment = EnumText.Of(environment),
                    Now,
                });
        }

        var personId = await connection.QuerySingleAsync<long>(
            """
            INSERT INTO person (source, display_name, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Source, N'Terceirizado', @Now, @Now)
            """,
            new { Source = EnumText.Of(PersonSource.Manual), Now });
        await connection.ExecuteAsync(
            """
            INSERT INTO person (source, entra_object_id, display_name, account_enabled, created_at, updated_at)
            VALUES (@Source, @ObjectId, N'Colaborador', 1, @Now, @Now)
            """,
            new { Source = EnumText.Of(PersonSource.Entra), ObjectId = Guid.NewGuid(), Now });

        var assetId = await InsertAssetAsync(connection, "A-1", AssetType.Notebook, AssetStatus.InStock);
        var start = new DateOnly(2020, 1, 1);
        foreach (var reason in Enum.GetValues<AssignmentEndReason>())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO asset_assignment (asset_id, person_id, start_date, end_date, end_reason, note, created_by, created_at, closed_by, closed_at)
                VALUES (@AssetId, @PersonId, @Start, @End, @Reason, N'nota', N'admin@spin', @Now, N'admin@spin', @Now)
                """,
                new { AssetId = assetId, PersonId = personId, Start = start, End = start.AddDays(1), Reason = EnumText.Of(reason), Now });
            start = start.AddDays(10);
        }

        foreach (var status in Enum.GetValues<SyncStatus>())
        {
            await connection.ExecuteAsync(
                "INSERT INTO sync_run (started_at, finished_at, triggered_by, status) VALUES (@Now, @Now, N'system', @Status)",
                new { Now, Status = EnumText.Of(status) });
        }

        var reasons = (await connection.QueryAsync<string>("SELECT end_reason FROM asset_assignment ORDER BY start_date"))
            .Select(EnumText.Parse<AssignmentEndReason>)
            .ToList();
        reasons.ShouldBe(Enum.GetValues<AssignmentEndReason>());
    }

    [Fact]
    public async Task Every_license_enum_value_round_trips_and_is_accepted_by_the_schema()
    {
        await using var connection = Open();

        await RoundTrip<LicenseKind>(connection);
        await RoundTrip<LicenseMetric>(connection);
        await RoundTrip<LicenseOrigin>(connection);
        await RoundTrip<LicenseBilling>(connection);
        await RoundTrip<CostPeriod>(connection);
        await RoundTrip<LicenseSource>(connection);
        await RoundTrip<GrantEndReason>(connection);

        EnumText.Of(LicenseOrigin.PartnerBenefit).ShouldBe("partner_benefit");
        EnumText.Of(LicenseBilling.IncludedInPackage).ShouldBe("included_in_package");
        EnumText.Of(GrantEndReason.LicenseDeactivated).ShouldBe("license_deactivated");

        var packageId = await connection.QuerySingleAsync<long>(
            """
            INSERT INTO license (kind, name, source, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Kind, N'Pacote', @Source, @Now, @Now)
            """,
            new { Kind = EnumText.Of(LicenseKind.Package), Source = EnumText.Of(LicenseSource.Manual), Now });

        var index = 0;
        foreach (var metric in Enum.GetValues<LicenseMetric>())
        {
            foreach (var origin in Enum.GetValues<LicenseOrigin>().Where(o => o != LicenseOrigin.Oem || metric is LicenseMetric.PerDevice or LicenseMetric.PerCore))
            {
                foreach (var billing in Enum.GetValues<LicenseBilling>())
                {
                    var period = Enum.GetValues<CostPeriod>()[index % 3];
                    await connection.ExecuteAsync(
                        """
                        INSERT INTO license (kind, parent_id, name, metric, quantity, origin, billing, cost, cost_period, source, created_at, updated_at)
                        VALUES (@Kind, @ParentId, @Name, @Metric, 1, @Origin, @Billing, 12.34, @Period, @Source, @Now, @Now)
                        """,
                        new
                        {
                            Kind = EnumText.Of(LicenseKind.License),
                            ParentId = packageId,
                            Name = $"L-{index++}",
                            Metric = EnumText.Of(metric),
                            Origin = EnumText.Of(origin),
                            Billing = EnumText.Of(billing),
                            Period = EnumText.Of(period),
                            Source = EnumText.Of(LicenseSource.Manual),
                            Now,
                        });
                }
            }
        }

        (await connection.QuerySingleAsync<decimal>("SELECT TOP 1 cost FROM license WHERE cost IS NOT NULL")).ShouldBe(12.34m);
        (await connection.QuerySingleAsync<int>("SELECT COUNT(DISTINCT cost_period) FROM license")).ShouldBe(3);

        var personId = await connection.QuerySingleAsync<long>(
            "INSERT INTO person (source, display_name, created_at, updated_at) OUTPUT INSERTED.id VALUES ('manual', N'A', @Now, @Now)",
            new { Now });
        var licenseId = await connection.QuerySingleAsync<long>("SELECT TOP 1 id FROM license WHERE kind = 'license' ORDER BY id");
        var start = new DateOnly(2020, 1, 1);
        foreach (var reason in Enum.GetValues<GrantEndReason>())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO license_grant (license_id, person_id, source, start_date, end_date, end_reason, note, created_by, created_at, closed_by, closed_at)
                VALUES (@LicenseId, @PersonId, @Source, @Start, @Start, @Reason, N'nota', N'admin@spin', @Now, N'admin@spin', @Now)
                """,
                new { LicenseId = licenseId, PersonId = personId, Source = EnumText.Of(LicenseSource.Entra), Start = start, Reason = EnumText.Of(reason), Now });
            start = start.AddDays(10);
        }

        var reasons = (await connection.QueryAsync<string>("SELECT end_reason FROM license_grant ORDER BY start_date"))
            .Select(EnumText.Parse<GrantEndReason>)
            .ToList();
        reasons.ShouldBe(Enum.GetValues<GrantEndReason>());
    }

    [Fact]
    public async Task Dates_and_moments_round_trip()
    {
        await using var connection = Open();

        var date = new DateOnly(2026, 2, 28);
        (await connection.QuerySingleAsync<DateOnly>("SELECT CAST(@Value AS date)", new { Value = date })).ShouldBe(date);

        var moment = await connection.QuerySingleAsync<DateTimeOffset>("SELECT CAST(@Value AS datetimeoffset(3))", new { Value = Now });
        moment.ShouldBe(Now);
        moment.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task Second_open_assignment_for_the_same_asset_is_rejected()
    {
        await using var connection = Open();
        var personId = await connection.QuerySingleAsync<long>(
            "INSERT INTO person (source, display_name, created_at, updated_at) OUTPUT INSERTED.id VALUES ('manual', N'A', @Now, @Now)",
            new { Now });
        var assetId = await InsertAssetAsync(connection, "NB-001", AssetType.Notebook, AssetStatus.InUse);

        const string openAssignment = """
            INSERT INTO asset_assignment (asset_id, person_id, start_date, created_by, created_at)
            VALUES (@AssetId, @PersonId, '2026-01-01', N'admin@spin', @Now)
            """;
        await connection.ExecuteAsync(openAssignment, new { AssetId = assetId, PersonId = personId, Now });

        var error = await Should.ThrowAsync<SqlException>(() =>
            connection.ExecuteAsync(openAssignment, new { AssetId = assetId, PersonId = personId, Now }));
        error.Number.ShouldBe(SqlErrors.UniqueIndex);
        SqlErrors.TryGetConstraintName(error.Message).ShouldBe("ux_asset_assignment_open");
    }

    [Fact]
    public async Task Asset_tag_is_unique_ignoring_case_and_surrounding_spaces()
    {
        await using var connection = Open();
        await InsertAssetAsync(connection, "NB-001", AssetType.Notebook, AssetStatus.InStock);

        var error = await Should.ThrowAsync<SqlException>(() =>
            InsertAssetAsync(connection, " nb-001", AssetType.Notebook, AssetStatus.InStock));
        error.Number.ShouldBe(SqlErrors.UniqueIndex);
        SqlErrors.TryGetConstraintName(error.Message).ShouldBe("ux_asset_tag");
    }

    [Fact]
    public async Task Access_and_offboarding_enums_round_trip_and_fit_the_schema()
    {
        await using var connection = Open();

        await RoundTrip<AccessEndReason>(connection);
        await RoundTrip<OffboardingStatus>(connection);
        await RoundTrip<OffboardingTaskKind>(connection);
        await RoundTrip<OffboardingTaskStatus>(connection);

        EnumText.Of(OffboardingTaskStatus.NotApplicable).ShouldBe("not_applicable");
        EnumText.Of(OffboardingTaskKind.TransferHolder).ShouldBe("transfer_holder");
        EnumText.Of(OffboardingTaskKind.ReduceSeat).ShouldBe("reduce_seat");
        EnumText.Of(AssignmentEndReason.Offboarding).ShouldBe("offboarding");
        EnumText.Of(GrantEndReason.Offboarding).ShouldBe("offboarding");
        EnumText.Of(AccessEndReason.Offboarding).ShouldBe("offboarding");

        var personId = await connection.QuerySingleAsync<long>(
            "INSERT INTO person (source, display_name, created_at, updated_at) OUTPUT INSERTED.id VALUES ('manual', N'Ana', @Now, @Now)",
            new { Now });
        var systemId = await connection.QuerySingleAsync<long>(
            "INSERT INTO access_system (name, created_at, updated_at) OUTPUT INSERTED.id VALUES (N'ERP', @Now, @Now)", new { Now });

        var start = new DateOnly(2020, 1, 1);
        foreach (var reason in Enum.GetValues<AccessEndReason>())
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO access_grant (system_id, person_id, account, start_date, end_date, end_reason, note, created_by, created_at, closed_by, closed_at)
                VALUES (@SystemId, @PersonId, N'ana', @Start, @End, @Reason, N'nota', N'admin@spin', @Now, N'admin@spin', @Now)
                """,
                new { SystemId = systemId, PersonId = personId, Start = start, End = start.AddDays(1), Reason = EnumText.Of(reason), Now });
            start = start.AddDays(10);
        }

        (await connection.QueryAsync<string>("SELECT end_reason FROM access_grant ORDER BY start_date"))
            .Select(EnumText.Parse<AccessEndReason>).ShouldBe(Enum.GetValues<AccessEndReason>());

        foreach (var status in new[] { OffboardingStatus.Open, OffboardingStatus.Cancelled })
        {
            var closed = status != OffboardingStatus.Open;
            await connection.ExecuteAsync(
                """
                INSERT INTO offboarding (person_id, status, opened_by, opened_at, checklist_generated_at, closed_by, closed_at)
                VALUES (@PersonId, @Status, N'admin@spin', @Now, @Now, @ClosedBy, @ClosedAt)
                """,
                new { PersonId = personId, Status = EnumText.Of(status), ClosedBy = closed ? "admin@spin" : null, ClosedAt = closed ? Now : (DateTimeOffset?)null, Now });
        }

        var offboardingId = await connection.QuerySingleAsync<long>(
            """
            INSERT INTO offboarding (person_id, status, effective_date, opened_by, opened_at, checklist_generated_at, closed_by, closed_at)
            OUTPUT INSERTED.id
            VALUES (@PersonId, @Status, @Effective, N'admin@spin', @Now, @Now, N'admin@spin', @Now)
            """,
            new { PersonId = personId, Status = EnumText.Of(OffboardingStatus.Completed), Effective = new DateOnly(2026, 3, 1), Now });

        var licenseId = await connection.QuerySingleAsync<long>(
            "INSERT INTO license (kind, name, metric, created_at, updated_at) OUTPUT INSERTED.id VALUES ('license', N'VS', 'per_person', @Now, @Now)",
            new { Now });
        foreach (var status in Enum.GetValues<OffboardingTaskStatus>())
        {
            var resolved = status != OffboardingTaskStatus.Pending;
            var holderLicense = await connection.QuerySingleAsync<long>(
                "INSERT INTO license (kind, name, metric, created_at, updated_at) OUTPUT INSERTED.id VALUES ('license', @Name, 'per_person', @Now, @Now)",
                new { Name = $"L-{status}", Now });
            await connection.ExecuteAsync(
                """
                INSERT INTO offboarding_task (offboarding_id, kind, license_id, status, justification, resolved_by, resolved_at, created_at)
                VALUES (@OffboardingId, @Kind, @LicenseId, @Status, N'motivo', @ResolvedBy, @ResolvedAt, @Now)
                """,
                new
                {
                    OffboardingId = offboardingId,
                    Kind = EnumText.Of(OffboardingTaskKind.TransferHolder),
                    LicenseId = holderLicense,
                    Status = EnumText.Of(status),
                    ResolvedBy = resolved ? "admin@spin" : null,
                    ResolvedAt = resolved ? Now : (DateTimeOffset?)null,
                    Now,
                });
        }

        (await connection.QueryAsync<string>("SELECT status FROM offboarding_task ORDER BY id"))
            .Select(EnumText.Parse<OffboardingTaskStatus>).ShouldBe(Enum.GetValues<OffboardingTaskStatus>());
        (await connection.QueryAsync<string>("SELECT status FROM offboarding ORDER BY id"))
            .Select(EnumText.Parse<OffboardingStatus>)
            .ShouldBe([OffboardingStatus.Open, OffboardingStatus.Cancelled, OffboardingStatus.Completed]);
        licenseId.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Alert_enums_round_trip_and_fit_the_schema()
    {
        await using var connection = Open();

        await RoundTrip<AlertRule>(connection);
        await RoundTrip<AlertSeverity>(connection);
        await RoundTrip<AlertCloseReason>(connection);

        EnumText.Of(AlertRule.DevTestInProduction).ShouldBe("dev_test_in_production");
        EnumText.Of(AlertRule.DisabledAccountWithItems).ShouldBe("disabled_account_with_items");
        EnumText.Of(AlertCloseReason.BandChanged).ShouldBe("band_changed");
        EnumText.Of(AlertSeverity.Critical).ShouldBe("critical");

        var licenseId = await connection.QuerySingleAsync<long>(
            "INSERT INTO license (kind, name, metric, created_at, updated_at) OUTPUT INSERTED.id VALUES ('license', N'L', 'per_person', @Now, @Now)",
            new { Now });

        const string insert = """
            INSERT INTO alert ([rule], severity, dedup_key, band, target_date, license_id, payload, opened_at, last_seen_at, closed_at, close_reason)
            VALUES (@Rule, @Severity, @Key, @Band, @TargetDate, @LicenseId, N'{}', @Now, @Now, @Now, @CloseReason)
            """;
        var renewal = new[] { AlertRule.LicenseEnd, AlertRule.LicenseBilling };
        var index = 0;
        foreach (var rule in Enum.GetValues<AlertRule>())
        {
            var isRenewal = renewal.Contains(rule);
            await connection.ExecuteAsync(insert, new
            {
                Rule = EnumText.Of(rule),
                Severity = EnumText.Of(Enum.GetValues<AlertSeverity>()[index % 3]),
                Key = $"k-{index++}",
                Band = isRenewal ? 30 : (int?)null,
                TargetDate = isRenewal ? new DateOnly(2026, 4, 1) : (DateOnly?)null,
                LicenseId = isRenewal ? licenseId : (long?)null,
                CloseReason = EnumText.Of(isRenewal ? AlertCloseReason.BandChanged : AlertCloseReason.Resolved),
                Now,
            });
        }

        (await connection.QueryAsync<string>("SELECT [rule] FROM alert ORDER BY id"))
            .Select(EnumText.Parse<AlertRule>).ShouldBe(Enum.GetValues<AlertRule>());
        (await connection.QueryAsync<string>("SELECT DISTINCT severity FROM alert"))
            .Select(EnumText.Parse<AlertSeverity>).Order().ShouldBe(Enum.GetValues<AlertSeverity>());
        (await connection.QueryAsync<string>("SELECT DISTINCT close_reason FROM alert"))
            .Select(EnumText.Parse<AlertCloseReason>).Order().ShouldBe(Enum.GetValues<AlertCloseReason>());
    }

    private static async Task RoundTrip<T>(SqlConnection connection)
        where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            var text = await connection.QuerySingleAsync<string>("SELECT @Value", new { Value = EnumText.Of(value) });
            EnumText.Parse<T>(text).ShouldBe(value);
        }
    }

    private static Task<long> InsertAssetAsync(SqlConnection connection, string tag, AssetType type, AssetStatus status) =>
        connection.QuerySingleAsync<long>(
            """
            INSERT INTO asset (asset_tag, type, status, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Tag, @Type, @Status, @Now, @Now)
            """,
            new { Tag = tag, Type = EnumText.Of(type), Status = EnumText.Of(status), Now });
}
