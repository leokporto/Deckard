using Microsoft.Data.SqlClient;
using Polly;
using Polly.Retry;

namespace Deckard.Infrastructure.Data;

public static class DatabaseStartup
{
    /// <summary>
    /// Waits up to ~1 min for the database: the VM restarting together with the host, or a dev container
    /// still starting. Login errors are not retried because they need a configuration change.
    /// </summary>
    public static async Task WaitForDatabaseAsync(string connectionString, Action<string> onRetry, CancellationToken cancellationToken)
    {
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 6,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromSeconds(1),
                MaxDelay = TimeSpan.FromSeconds(20),
                ShouldHandle = new PredicateBuilder().Handle<SqlException>(e => SqlErrors.IsTransient(e) || e.Number is 10061 or 0),
                OnRetry = args =>
                {
                    var number = (args.Outcome.Exception as SqlException)?.Number;
                    onRetry($"Database not ready (error {number}); retry {args.AttemptNumber + 1} in {args.RetryDelay}");
                    return ValueTask.CompletedTask;
                },
            })
            .Build();

        await pipeline.ExecuteAsync(async token =>
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(token);
            await using var command = new SqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(token);
        }, cancellationToken);
    }
}
