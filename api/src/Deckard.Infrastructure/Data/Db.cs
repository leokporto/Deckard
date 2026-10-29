using System.Data;
using Microsoft.Data.SqlClient;
using Polly;
using Polly.Registry;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// Every database call goes through the "sql" pipeline. Writes retry the whole transaction,
/// never a single statement inside it (constitution IX).
/// </summary>
public sealed class Db(SqlConnectionFactory connections, ResiliencePipelineProvider<string> pipelines)
{
    private const string OpenFailureMarker = "deckard.open-failure";

    private readonly ResiliencePipeline pipeline = pipelines.GetPipeline(SqlResilience.PipelineName);

    public Task<T> ReadAsync<T>(Func<SqlConnection, CancellationToken, Task<T>> work, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async token =>
        {
            await using var connection = await OpenAsync(token);
            return await work(connection, token);
        }, cancellationToken);

    /// <param name="commitWhen">When given and false for the result, the transaction is rolled back
    /// (a business rule refused the operation after some statements ran).</param>
    public Task<T> InTransactionAsync<T>(
        Func<SqlConnection, SqlTransaction, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default,
        Func<T, bool>? commitWhen = null) =>
        ExecuteAsync(async token =>
        {
            await using var connection = await OpenAsync(token);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            var result = await work(connection, transaction, token);
            if (commitWhen is null || commitWhen(result))
            {
                await transaction.CommitAsync(token);
            }
            else
            {
                await transaction.RollbackAsync(token);
            }

            return result;
        }, cancellationToken);

    private async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await pipeline.ExecuteAsync(async token => await operation(token), cancellationToken);
        }
        catch (SqlException exception) when (exception.Data.Contains(OpenFailureMarker))
        {
            throw new DatabaseUnavailableException(exception);
        }
    }

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = connections.Create();
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch (SqlException exception)
        {
            await connection.DisposeAsync();
            exception.Data[OpenFailureMarker] = true;
            throw;
        }
    }
}
