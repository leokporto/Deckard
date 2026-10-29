using Deckard.IntegrationTests.Infrastructure;
using Deckard.Migrator;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace Deckard.IntegrationTests.Infrastructure;

/// <summary>
/// One SQL Server container per test assembly, migrated with the real DbUp scripts (research R13).
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string ResetSql = """
        DELETE FROM asset_assignment;
        DELETE FROM asset_status_change;
        DELETE FROM asset;
        DELETE FROM person;
        DELETE FROM sync_run;
        """;

    private readonly MsSqlContainer container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    public string ConnectionString { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        await container.StartAsync();

        var master = new SqlConnectionStringBuilder(container.GetConnectionString());
        ConnectionString = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = "deckard" }.ConnectionString;

        MigrationRunner.Run(ConnectionString, ensureDatabase: true);

        // Azure SQL Database runs with READ_COMMITTED_SNAPSHOT ON; mirror it (research R4).
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("ALTER DATABASE deckard SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE", connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task ResetAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(ResetSql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Holds the Entra sync application lock until disposed, as a sync in progress would.</summary>
    public async Task<IAsyncDisposable> HoldSyncLockAsync()
    {
        var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        var transaction = connection.BeginTransaction();
        await using var command = new SqlCommand(
            "EXEC sp_getapplock @Resource = N'deckard:entra-sync', @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
            connection,
            transaction);
        await command.ExecuteNonQueryAsync();
        return new HeldLock(connection, transaction);
    }

    private sealed class HeldLock(SqlConnection connection, SqlTransaction transaction) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await transaction.RollbackAsync();
            await connection.DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync() => await container.DisposeAsync();
}
