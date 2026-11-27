using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Graph;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class SyncEndpoints
{
    public static IEndpointRouteBuilder MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/sync/entra", RunAsync).RequireAuthorization(Policies.Admin);
        app.MapGet("/api/sync/entra/last", LastAsync).RequireAuthorization(Policies.Reader);
        app.MapGet("/api/sync/entra/runs", RunsAsync).RequireAuthorization(Policies.Admin);
        return app;
    }

    /// <summary>History of sync runs, the record of the daily routine (feature 005, FR-006).</summary>
    private static async Task<Results<Ok<SyncRunResponse[]>, ValidationProblem>> RunsAsync(
        SyncRunStore runs, CancellationToken ct, int limit = 30)
    {
        if (limit is < 1 or > 100)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["limit"] = ["O limite deve estar entre 1 e 100."],
            });
        }

        var rows = await runs.ListAsync(limit, ct);
        return TypedResults.Ok(rows.Select(ToResponse).ToArray());
    }

    // A failure is expected on this route (Entra or database unavailable), so the 503 is part of the signature.
    private static async Task<Results<Ok<SyncRunResponse>, Conflict<ProblemDetails>, ProblemHttpResult>> RunAsync(
        EntraSyncService sync, CurrentUser user, CancellationToken ct)
    {
        var result = await sync.RunAsync(user.Username, ct);
        return result.Outcome switch
        {
            SyncOutcome.Succeeded => TypedResults.Ok(ToResponse(result.Run!)),
            SyncOutcome.AlreadyRunning => TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Sincronização em andamento",
                Detail = "Já há uma sincronização com o Entra ID em andamento. Aguarde e tente de novo.",
            }),
            _ => TypedResults.Problem(
                title: "Falha na sincronização",
                detail: "Não foi possível sincronizar com o Entra ID. Nenhum dado foi alterado. Tente novamente.",
                statusCode: StatusCodes.Status503ServiceUnavailable,
                extensions: new Dictionary<string, object?> { ["syncRunId"] = result.Run!.Id }),
        };
    }

    private static async Task<Ok<LastSyncResponse>> LastAsync(SyncRunStore runs, CancellationToken ct)
    {
        var last = await runs.GetLastAsync(ct);
        return TypedResults.Ok(new LastSyncResponse(last is null ? null : ToResponse(last)));
    }

    private static SyncRunResponse ToResponse(SyncRunRow r) =>
        new(r.Id, r.StartedAt, r.FinishedAt, r.TriggeredBy, r.Status, r.CreatedCount, r.UpdatedCount, r.DisabledCount,
            r.LicensesCreated, r.LicensesUpdated, r.LicensesDeactivated, r.GrantsOpened, r.GrantsClosed, r.ErrorMessage);
}
