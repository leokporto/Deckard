using Deckard.Api.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Deckard.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // Must never query the database: a database outage must not make the container unhealthy and
        // get it restarted; the API recovers on its own when the database returns.
        app.MapGet("/api/health", Ok<HealthResponse> () => TypedResults.Ok(new HealthResponse("ok")))
            .AllowAnonymous();

        return app;
    }
}
