using Deckard.Api.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Deckard.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // Must never query the database: Docker calls this every 30 s, and an open session would keep
        // the Azure SQL serverless database from auto-pausing and burn the free monthly quota (research R7).
        app.MapGet("/api/health", Ok<HealthResponse> () => TypedResults.Ok(new HealthResponse("ok")))
            .AllowAnonymous();

        return app;
    }
}
