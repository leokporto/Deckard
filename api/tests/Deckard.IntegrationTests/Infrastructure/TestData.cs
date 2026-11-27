using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Deckard.IntegrationTests.Infrastructure;

/// <summary>
/// Inserts rows directly through SQL so a test does not depend on other endpoints.
/// </summary>
public sealed class TestData(string connectionString)
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    public async Task<long> EntraPersonAsync(string name, string? email = null, bool accountEnabled = true, Guid? objectId = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO person (source, entra_object_id, display_name, email, job_title, department, account_enabled, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES ('entra', @ObjectId, @Name, @Email, N'Analista', N'TI', @AccountEnabled, @Now, @Now)
            """,
            new { ObjectId = objectId ?? Guid.NewGuid(), Name = name, Email = email, AccountEnabled = accountEnabled, Now });
    }

    public async Task<long> ManualPersonAsync(string name, string? email = null, bool isActive = true)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO person (source, display_name, email, is_active, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES ('manual', @Name, @Email, @IsActive, @Now, @Now)
            """,
            new { Name = name, Email = email, IsActive = isActive, Now });
    }

    public async Task<long> AssetAsync(string tag, string type = "notebook", string status = "in_stock")
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO asset (asset_tag, type, status, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Tag, @Type, @Status, @Now, @Now)
            """,
            new { Tag = tag, Type = type, Status = status, Now });
    }

    public async Task OpenAssignmentAsync(long assetId, long personId, DateOnly start)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.ExecuteAsync(
            """
            INSERT INTO asset_assignment (asset_id, person_id, start_date, created_by, created_at)
            VALUES (@AssetId, @PersonId, @Start, N'seed@spin', @Now)
            """,
            new { AssetId = assetId, PersonId = personId, Start = start.ToDateTime(TimeOnly.MinValue), Now });
    }

    public async Task<long> ServerAsync(
        string tag, string type = "physical_server", int? cpuCores = null, long? hostAssetId = null, string environment = "production")
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO asset (asset_tag, type, status, environment, cpu_cores, host_asset_id, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Tag, @Type, N'in_use', @Environment, @CpuCores, @HostAssetId, @Now, @Now)
            """,
            new { Tag = tag, Type = type, Environment = environment, CpuCores = cpuCores, HostAssetId = hostAssetId, Now });
    }

    public async Task<long> LicenseAsync(
        string name,
        string metric = "per_person",
        int? quantity = 1,
        string? origin = null,
        string? billing = null,
        long? parentId = null,
        DateOnly? endDate = null,
        bool isActive = true,
        bool devTestOnly = false,
        long? holderPersonId = null,
        DateOnly? nextBillingDate = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO license (kind, parent_id, name, metric, quantity, origin, billing, end_date, next_billing_date,
                                 holder_person_id, dev_test_only, is_active, source, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (N'license', @ParentId, @Name, @Metric, @Quantity, @Origin, @Billing, @EndDate, @NextBillingDate,
                    @HolderPersonId, @DevTestOnly, @IsActive, N'manual', @Now, @Now)
            """,
            new
            {
                ParentId = parentId,
                Name = name,
                Metric = metric,
                Quantity = quantity,
                Origin = origin,
                Billing = billing,
                EndDate = endDate?.ToDateTime(TimeOnly.MinValue),
                NextBillingDate = nextBillingDate?.ToDateTime(TimeOnly.MinValue),
                HolderPersonId = holderPersonId,
                DevTestOnly = devTestOnly,
                IsActive = isActive,
                Now,
            });
    }

    public async Task<long> PackageAsync(string name, DateOnly? endDate = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO license (kind, name, end_date, source, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (N'package', @Name, @EndDate, N'manual', @Now, @Now)
            """,
            new { Name = name, EndDate = endDate?.ToDateTime(TimeOnly.MinValue), Now });
    }

    public async Task<long> EntraLicenseAsync(string skuPartNumber, Guid skuId, int quantity, string name)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO license (kind, name, vendor, metric, quantity, origin, billing, source, sku_part_number, sku_id, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (N'license', @Name, N'Microsoft', N'per_person', @Quantity, N'subscription', N'per_seat', N'entra', @SkuPartNumber, @SkuId, @Now, @Now)
            """,
            new { Name = name, Quantity = quantity, SkuPartNumber = skuPartNumber, SkuId = skuId, Now });
    }

    public async Task<long> GrantAsync(
        long licenseId, long? personId = null, long? assetId = null, int? units = null, DateOnly? start = null, string source = "manual")
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO license_grant (license_id, person_id, asset_id, units, source, start_date, created_by, created_at)
            OUTPUT INSERTED.id
            VALUES (@LicenseId, @PersonId, @AssetId, @Units, @Source, @Start, N'seed@spin', @Now)
            """,
            new
            {
                LicenseId = licenseId,
                PersonId = personId,
                AssetId = assetId,
                Units = units,
                Source = source,
                Start = (start ?? new DateOnly(2026, 1, 15)).ToDateTime(TimeOnly.MinValue),
                Now,
            });
    }

    public async Task<long> AccessSystemAsync(string name, bool isActive = true)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO access_system (name, is_active, created_at, updated_at)
            OUTPUT INSERTED.id
            VALUES (@Name, @IsActive, @Now, @Now)
            """,
            new { Name = name, IsActive = isActive, Now });
    }

    public async Task<long> AccessGrantAsync(long systemId, long personId, string account, DateOnly? start = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO access_grant (system_id, person_id, account, start_date, created_by, created_at)
            OUTPUT INSERTED.id
            VALUES (@SystemId, @PersonId, @Account, @Start, N'seed@spin', @Now)
            """,
            new
            {
                SystemId = systemId,
                PersonId = personId,
                Account = account,
                Start = (start ?? new DateOnly(2026, 1, 15)).ToDateTime(TimeOnly.MinValue),
                Now,
            });
    }

    /// <summary>Marks an existing person as offboarded: a completed, not reinstated offboarding (research R2).</summary>
    public async Task<long> OffboardedPersonAsync(long personId, DateOnly effectiveDate)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO offboarding (person_id, status, effective_date, opened_by, opened_at, checklist_generated_at, closed_by, closed_at)
            OUTPUT INSERTED.id
            VALUES (@PersonId, 'completed', @EffectiveDate, N'seed@spin', @Now, @Now, N'seed@spin', @Now)
            """,
            new { PersonId = personId, EffectiveDate = effectiveDate.ToDateTime(TimeOnly.MinValue), Now });
    }

    public async Task<long> AlertAsync(
        string rule,
        string severity,
        string dedupKey,
        string payloadJson = "{}",
        long? licenseId = null,
        long? personId = null,
        long? assetId = null,
        int? band = null,
        DateOnly? targetDate = null,
        DateTimeOffset? openedAt = null,
        DateTimeOffset? closedAt = null,
        string? closeReason = null)
    {
        await using var connection = new SqlConnection(connectionString);
        var opened = openedAt ?? Now;
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO alert ([rule], severity, dedup_key, band, target_date, license_id, person_id, asset_id, payload,
                               opened_at, last_seen_at, closed_at, close_reason)
            OUTPUT INSERTED.id
            VALUES (@Rule, @Severity, @DedupKey, @Band, @TargetDate, @LicenseId, @PersonId, @AssetId, @Payload,
                    @OpenedAt, @OpenedAt, @ClosedAt, @CloseReason)
            """,
            new
            {
                Rule = rule,
                Severity = severity,
                DedupKey = dedupKey,
                Band = band,
                TargetDate = targetDate?.ToDateTime(TimeOnly.MinValue),
                LicenseId = licenseId,
                PersonId = personId,
                AssetId = assetId,
                Payload = payloadJson,
                OpenedAt = opened,
                ClosedAt = closedAt,
                CloseReason = closeReason,
            });
    }

    public async Task<long> SyncRunAsync(string status, DateTimeOffset startedAt, string triggeredBy = "admin@spin", string? error = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.QuerySingleAsync<long>(
            """
            INSERT INTO sync_run (started_at, finished_at, triggered_by, status, error_message)
            OUTPUT INSERTED.id
            VALUES (@StartedAt, @StartedAt, @TriggeredBy, @Status, @Error)
            """,
            new { StartedAt = startedAt, TriggeredBy = triggeredBy, Status = status, Error = error });
    }

    public async Task<T> ScalarAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return await connection.ExecuteScalarAsync<T>(sql, parameters) ?? throw new InvalidOperationException("No value.");
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new SqlConnection(connectionString);
        return (await connection.QueryAsync<T>(sql, parameters)).AsList();
    }
}

public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static Task<T?> ReadAsync<T>(this HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<T>(Options, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, Options, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PutAsJsonAsync(url, body, Options, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> Get(this HttpClient client, string url) =>
        client.GetAsync(url, TestContext.Current.CancellationToken);
}
