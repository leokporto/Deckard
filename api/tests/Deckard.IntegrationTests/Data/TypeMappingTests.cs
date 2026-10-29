using Dapper;
using Deckard.Core.Assets;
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
