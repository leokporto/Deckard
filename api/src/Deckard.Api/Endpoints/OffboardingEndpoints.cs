using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.Assets;
using Deckard.Core.Offboarding;
using Deckard.Core.Time;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class OffboardingEndpoints
{
    internal const string OffboardingNotFound = "Desligamento não encontrado.";
    private const string TaskNotFound = "Tarefa não encontrada.";

    public static IEndpointRouteBuilder MapOffboardingEndpoints(this IEndpointRouteBuilder app)
    {
        var reader = app.MapGroup("/api/offboardings").RequireAuthorization(Policies.Reader);
        reader.MapGet("/{id:long}", GetAsync);

        var admin = app.MapGroup("/api/offboardings").RequireAuthorization(Policies.Admin);
        admin.MapPost("/{id:long}/refresh", RefreshAsync);
        admin.MapPost("/{id:long}/complete", CompleteAsync).WithValidation<CompleteRequest>();
        admin.MapPost("/{id:long}/cancel", CancelAsync);

        var tasks = app.MapGroup("/api/offboarding-tasks").RequireAuthorization(Policies.Admin);
        tasks.MapPost("/{taskId:long}/resolve", ResolveAsync).WithValidation<ResolveTaskRequest>();
        tasks.MapPost("/{taskId:long}/reopen", ReopenAsync);

        return app;
    }

    private static async Task<Results<Ok<OffboardingDetail>, NotFound<ProblemDetails>>> GetAsync(long id, OffboardingStore store, CancellationToken ct)
    {
        var offboarding = await store.GetAsync(id, ct);
        return offboarding is null ? Problems.NotFound(OffboardingNotFound) : TypedResults.Ok(OffboardingMapping.ToDetail(offboarding));
    }

    private static async Task<Results<Ok<OffboardingDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> RefreshAsync(
        long id, Offboardings writes, OffboardingStore store, CancellationToken ct) =>
        await DetailOrErrorAsync(await writes.RefreshAsync(id, ct), store, ct);

    private static async Task<Results<Ok<OffboardingDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> CancelAsync(
        long id, Offboardings writes, OffboardingStore store, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(await writes.CancelAsync(id, user.Username, ct), store, ct);

    /// <summary>
    /// "Desligar". A refusal for pending tasks or items without a task carries the "missing" extension so the
    /// SPA shows what is left (FR-019, research R9).
    /// </summary>
    private static async Task<Results<Ok<OffboardingDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> CompleteAsync(
        long id, CompleteRequest request, Offboardings writes, OffboardingStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct)
    {
        var completion = await writes.CompleteAsync(id, PeriodRules.Resolve(request.EffectiveDate, calendar.Today), calendar.Today, user.Username, ct);
        if (completion.PendingTasks.Count > 0 || completion.Missing.Count > 0)
        {
            var missing = new MissingItems(
                completion.PendingTasks.Select(OffboardingMapping.ToTask).ToList(),
                completion.Missing.Select(OffboardingMapping.ToItemWithoutTask).ToList());
            return Problems.Conflict(completion.Result.Message!, "missing", missing);
        }

        return completion.Result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(OffboardingNotFound),
            WriteOutcome.Conflict => Problems.Conflict(completion.Result.Message!),
            _ => TypedResults.Ok(OffboardingMapping.ToDetail((await store.GetAsync(id, ct))!)),
        };
    }

    internal static async Task<Results<Ok<OffboardingDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> DetailOrErrorAsync(
        WriteResult result, OffboardingStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(OffboardingNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!),
            _ => TypedResults.Ok(OffboardingMapping.ToDetail((await store.GetAsync(result.Id, ct))!)),
        };

    private static async Task<Results<Ok<OffboardingTaskResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> ResolveAsync(
        long taskId, ResolveTaskRequest request, Offboardings writes, OffboardingStore store, CurrentUser user, CancellationToken ct) =>
        await TaskOrErrorAsync(await writes.ResolveTaskAsync(taskId, request.Status!.Value, request.Justification, user.Username, ct), store, ct);

    private static async Task<Results<Ok<OffboardingTaskResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> ReopenAsync(
        long taskId, Offboardings writes, OffboardingStore store, CancellationToken ct) =>
        await TaskOrErrorAsync(await writes.ReopenTaskAsync(taskId, ct), store, ct);

    private static async Task<Results<Ok<OffboardingTaskResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> TaskOrErrorAsync(
        WriteResult result, OffboardingStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => Problems.NotFound(TaskNotFound),
            WriteOutcome.Conflict => Problems.Conflict(result.Message!),
            _ => TypedResults.Ok(OffboardingMapping.ToTask((await store.GetTaskAsync(result.Id, ct))!)),
        };
}

/// <summary>Row → contract mapping shared by the offboarding and person endpoints.</summary>
internal static class OffboardingMapping
{
    public static TaskItemKind ItemKindOf(OffboardingTaskKind kind) => kind switch
    {
        OffboardingTaskKind.CollectAsset => TaskItemKind.AssetAssignment,
        OffboardingTaskKind.RemoveLicense or OffboardingTaskKind.ReduceSeat => TaskItemKind.LicenseGrant,
        OffboardingTaskKind.RevokeAccess => TaskItemKind.AccessGrant,
        _ => TaskItemKind.License,
    };

    public static OffboardingTaskResponse ToTask(OffboardingTaskRow t) =>
        new(t.Id, t.Kind, new TaskItem(ItemKindOf(t.Kind), t.ItemId, t.Label, t.IsOpen, t.LicenseSource), t.DueDate, t.Status,
            t.Justification, t.ResolvedBy, t.ResolvedAt, t.CreatedAt);

    public static OffboardingSummary ToSummary(OffboardingRow o) =>
        new(o.Id, o.Status, o.EffectiveDate, o.OpenedBy, o.OpenedAt, o.ClosedBy, o.ClosedAt, o.ReinstatedBy, o.ReinstatedAt,
            o.ResolvedCount, o.TaskCount);

    public static OffboardingDetail ToDetail(OffboardingDetailRow d)
    {
        var o = d.Offboarding;
        return new OffboardingDetail(
            o.Id, o.Status, o.EffectiveDate, o.OpenedBy, o.OpenedAt, o.ClosedBy, o.ClosedAt, o.ReinstatedBy, o.ReinstatedAt,
            o.ResolvedCount, o.TaskCount, new OffboardingPerson(o.PersonId, o.PersonName), o.ChecklistGeneratedAt,
            d.Tasks.Select(ToTask).ToList(), d.CanComplete);
    }

    public static ItemWithoutTask ToItemWithoutTask(PlannedTask t) =>
        new(t.Kind, new TaskItem(ItemKindOf(t.Kind), t.ItemId, t.Label, true, null));
}
