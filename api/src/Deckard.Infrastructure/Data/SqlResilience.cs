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
    /// 8 attempts with exponential backoff cover a paused database resuming (~1 min). The 90 s total
    /// stays below the 100 s after which Cloudflare ends the request (research R7).
    /// </summary>
    public static IServiceCollection AddSqlResilience(this IServiceCollection services)
    {
        services.AddResiliencePipeline(PipelineName, (builder, context) =>
        {
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Deckard.Database");

            builder
                .AddTimeout(TimeSpan.FromSeconds(90))
                .AddRetry(new RetryStrategyOptions
                {
                    MaxRetryAttempts = 7,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromSeconds(1),
                    MaxDelay = TimeSpan.FromSeconds(20),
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
                .AddTimeout(TimeSpan.FromSeconds(30));
        });

        return services;
    }
}
