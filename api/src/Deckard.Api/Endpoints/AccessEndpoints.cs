using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.Assets;
using Deckard.Core.Time;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class AccessEndpoints
{
    private const string SystemNotFound = "Sistema não encontrado.";
    private const string GrantNotFound = "Acesso não encontrado.";
    private const string SystemOrPersonNotFound = "Sistema ou pessoa não encontrado.";

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        var reader = app.MapGroup("/api/access-systems").RequireAuthorization(Policies.Reader);
        reader.MapGet("/", ListAsync);
        reader.MapGet("/{id:long}", GetAsync);

        var admin = app.MapGroup("/api/access-systems").RequireAuthorization(Policies.Admin);
        admin.MapPost("/", CreateAsync).WithValidation<SystemRequest>();
        admin.MapPut("/{id:long}", UpdateAsync).WithValidation<SystemRequest>();
        admin.MapPost("/{id:long}/deactivate", DeactivateAsync);
        admin.MapPost("/{id:long}/reactivate", ReactivateAsync);

        var grants = app.MapGroup("/api/access-grants").RequireAuthorization(Policies.Admin);
        grants.MapPost("/", GrantAsync).WithValidation<AccessGrantRequest>();
        grants.MapPost("/{id:long}/revoke", RevokeAsync).WithValidation<RevokeAccessRequest>();
        grants.MapPost("/{id:long}/correction", CorrectAsync).WithValidation<AccessCorrectionRequest>();

        return app;
    }

    private static async Task<Ok<AccessSystemListItem[]>> ListAsync(AccessStore store, CancellationToken ct)
    {
        var systems = await store.ListSystemsAsync(ct);
        return TypedResults.Ok(systems.Select(AccessMapping.ToListItem).ToArray());
    }

    private static async Task<Results<Ok<AccessSystemDetail>, NotFound<ProblemDetails>>> GetAsync(long id, AccessStore store, CancellationToken ct)
    {
        var system = await store.GetSystemAsync(id, ct);
        return system is null ? Problems.NotFound(SystemNotFound) : TypedResults.Ok(AccessMapping.ToDetail(system));
    }

    private static async Task<Results<Created<AccessSystemDetail>, ValidationProblem, Conflict<ProblemDetails>>> CreateAsync(
        SystemRequest request, AccessGrants writes, AccessStore store, CancellationToken ct)
    {
        var result = await writes.InsertSystemAsync(request.Name, request.Description, request.Notes, ct);
        var system = await store.GetSystemAsync(result.Id, ct);
        return TypedResults.Created($"/api/access-systems/{result.Id}", AccessMapping.ToDetail(system!));
    }

    private static async Task<Results<Ok<AccessSystemDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> UpdateAsync(
        long id, SystemRequest request, AccessGrants writes, AccessStore store, CancellationToken ct) =>
        await SystemOrErrorAsync(await writes.UpdateSystemAsync(id, request.Name, request.Description, request.Notes, ct), store, ct);

    /// <summary>The refusal lists the open accesses to revoke first (FR-002), read after the rollback.</summary>
    private static async Task<Results<Ok<AccessSystemDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> DeactivateAsync(
        long id, AccessGrants writes, AccessStore store, CancellationToken ct)
    {
        var result = await writes.DeactivateSystemAsync(id, ct);
        var system = await store.GetSystemAsync(id, ct);
        return result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(SystemNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!, "openGrants", system!.OpenGrants.Select(AccessMapping.ToGrant).ToArray()),
            _ => TypedResults.Ok(AccessMapping.ToDetail(system!)),
        };
    }

    private static async Task<Results<Ok<AccessSystemDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> ReactivateAsync(
        long id, AccessGrants writes, AccessStore store, CancellationToken ct)
    {
        var result = await writes.ReactivateSystemAsync(id, ct);
        return result.Outcome == WriteOutcome.NotFound
            ? Problems.NotFound(SystemNotFound)
            : TypedResults.Ok(AccessMapping.ToDetail((await store.GetSystemAsync(id, ct))!));
    }

    private static async Task<Results<Created<AccessGrantResponse>, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> GrantAsync(
        AccessGrantRequest request, AccessGrants writes, AccessStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct)
    {
        var result = await writes.GrantAsync(
            request.SystemId, request.PersonId, request.Account, PeriodRules.Resolve(request.StartDate, calendar.Today), request.Note, user.Username, ct);
        return result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(SystemOrPersonNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!),
            _ => TypedResults.Created($"/api/access-grants/{result.Id}", AccessMapping.ToGrant((await store.GetGrantAsync(result.Id, ct))!)),
        };
    }

    private static async Task<Results<Ok<AccessGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> RevokeAsync(
        long id, RevokeAccessRequest request, AccessGrants writes, AccessStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await GrantOrErrorAsync(await writes.RevokeAsync(id, PeriodRules.Resolve(request.EndDate, calendar.Today), request.Note, user.Username, ct), store, ct);

    private static async Task<Results<Ok<AccessGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> CorrectAsync(
        long id, AccessCorrectionRequest request, AccessGrants writes, AccessStore store, CurrentUser user, CancellationToken ct) =>
        await GrantOrErrorAsync(await writes.CorrectAsync(id, request.Note.Trim(), user.Username, ct), store, ct);

    private static async Task<Results<Ok<AccessSystemDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> SystemOrErrorAsync(
        WriteResult result, AccessStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(SystemNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!),
            _ => TypedResults.Ok(AccessMapping.ToDetail((await store.GetSystemAsync(result.Id, ct))!)),
        };

    private static async Task<Results<Ok<AccessGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> GrantOrErrorAsync(
        WriteResult result, AccessStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(GrantNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!),
            _ => TypedResults.Ok(AccessMapping.ToGrant((await store.GetGrantAsync(result.Id, ct))!)),
        };
}

/// <summary>Row → contract mapping shared by the access and person endpoints.</summary>
internal static class AccessMapping
{
    public static AccessSystemListItem ToListItem(AccessSystemRow s) => new(s.Id, s.Name, s.Description, s.IsActive, s.OpenGrantCount);

    public static AccessSystemDetail ToDetail(AccessSystemDetailRow d) =>
        new(d.System.Id, d.System.Name, d.System.Description, d.System.IsActive, d.System.OpenGrantCount, d.System.Notes,
            d.OpenGrants.Select(ToGrant).ToList(), d.System.CreatedAt, d.System.UpdatedAt);

    public static AccessGrantResponse ToGrant(AccessGrantRow g) =>
        new(g.Id, new AccessSystemRef(g.SystemId, g.SystemName), new AccessPersonRef(g.PersonId, g.PersonName), g.Account, g.StartDate,
            g.EndDate, g.EndReason, g.Note, g.CreatedBy, g.CreatedAt, g.ClosedBy, g.ClosedAt);
}

/// <summary>pt-BR ProblemDetails for the endpoints of feature 004.</summary>
internal static class Problems
{
    public static NotFound<ProblemDetails> NotFound(string detail) =>
        TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Não encontrado", Detail = detail });

    public static Conflict<ProblemDetails> Conflict(string detail, string? extension = null, object? value = null)
    {
        var problem = new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Conflito", Detail = detail };
        if (extension is not null)
        {
            problem.Extensions[extension] = value;
        }

        return TypedResults.Conflict(problem);
    }
}
