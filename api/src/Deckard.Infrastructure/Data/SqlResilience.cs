using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace Deckard.Infrastructure.Data;

public static class SqlResilience
{
    public const string PipelineName = "sql";

    /// <summary>
    /// Up to 4 executions of 15 s each, below the 100 s after which Cloudflare ends the request
    /// (specs/002-sqlserver-vm research R2).
    /// </summary>
    public static IServiceCollection AddSqlResilience(this IServiceCollection services)
    {
        services.AddResiliencePipeline(PipelineName, (builder, context) =>
        {
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Deckard.Database");

            builder
                .AddRetry(new RetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromMilliseconds(200),
                    ShouldHandle = new PredicateBuilder().Handle<SqlException>(SqlErrors.IsTransient),
                    OnRetry = args =>
                    {
                        var number = (args.Outcome.Exception as SqlException)?.Number;
                        logger.LogWarning(
                            "Transient database error {SqlErrorNumber}; retry {Attempt} in {Delay}",
                            number, args.AttemptNumber + 1, args.RetryDelay);
                        return ValueTask.CompletedTask;
                    },
                })
                .AddTimeout(TimeSpan.FromSeconds(15));
        });

        return services;
    }
}
