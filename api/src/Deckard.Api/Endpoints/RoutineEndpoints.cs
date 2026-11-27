using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Infrastructure.Jobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

/// <summary>Manual trigger of the daily routine and its in-memory status (research R3, FR-004, FR-005).</summary>
public static class RoutineEndpoints
{
    private const string StatusPath = "/api/routine/status";

    public static IEndpointRouteBuilder MapRoutineEndpoints(this IEndpointRouteBuilder app)
    {
        var routine = app.MapGroup("/api/routine").RequireAuthorization(Policies.Admin);
        routine.MapPost("/run", RunAsync);
        routine.MapGet("/status", Status);
        return app;
    }

    private static Results<Accepted<RoutineAccepted>, Conflict<ProblemDetails>> RunAsync(DailyRoutine routine, CurrentUser user)
    {
        var username = user.Username;
        if (routine.TryStart(username) is not { } acceptedAt)
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Rotina em andamento",
                Detail = "Já há uma execução da rotina em andamento. Aguarde e tente de novo.",
            });
        }

        return TypedResults.Accepted(StatusPath, new RoutineAccepted(acceptedAt, username));
    }

    private static Ok<RoutineStatus> Status(DailyRoutine routine)
    {
        var state = routine.Status;
        return TypedResults.Ok(new RoutineStatus(state.Running, state.StartedAt, state.Origin));
    }
}
