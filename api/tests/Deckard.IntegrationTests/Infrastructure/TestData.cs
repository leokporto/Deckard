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
