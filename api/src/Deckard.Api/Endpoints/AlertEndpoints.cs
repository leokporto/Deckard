using System.Text.Json;
using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.Alerts;
using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Notifications;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

/// <summary>Risk alerts, Admin only (FR-022); read marks are per user.</summary>
public static class AlertEndpoints
{
    private const string AlertNotFound = "Aviso não encontrado.";
    private const string OnlyOpenAlerts = "Só avisos abertos podem ser marcados como lidos.";

    public static IEndpointRouteBuilder MapAlertEndpoints(this IEndpointRouteBuilder app)
    {
        var alerts = app.MapGroup("/api/alerts").RequireAuthorization(Policies.Admin);
        alerts.MapGet("/", ListAsync).WithValidation<AlertQuery>();
        alerts.MapGet("/unread-count", UnreadCountAsync);
        alerts.MapPost("/{id:long}/read", MarkReadAsync);
        alerts.MapPost("/read-all", MarkAllReadAsync);
        return app;
    }

    private static async Task<Results<Ok<AlertItem[]>, ValidationProblem>> ListAsync(
        [AsParameters] AlertQuery query, AlertStore store, CurrentUser user, CancellationToken ct)
    {
        var filter = new AlertFilter(
            query.Status == "closed",
            EnumText.ParseOrNull<AlertSeverity>(query.Severity),
            EnumText.ParseOrNull<AlertRule>(query.Rule),
            query.Read,
            query.LicenseId,
            query.PersonId,
            query.AssetId);
        var rows = await store.ListAsync(filter, user.Username, ct);
        return TypedResults.Ok(rows.Select(ToItem).ToArray());
    }

    private static async Task<Ok<UnreadCount>> UnreadCountAsync(AlertStore store, CurrentUser user, CancellationToken ct) =>
        TypedResults.Ok(new UnreadCount(await store.CountUnreadAsync(user.Username, ct)));

    private static async Task<Results<NoContent, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> MarkReadAsync(
        long id, AlertStore store, CurrentUser user, TimeProvider time, CancellationToken ct) =>
        await store.MarkReadAsync(id, user.Username, time.GetUtcNow(), ct) switch
        {
            MarkReadOutcome.NotFound => Problems.NotFound(AlertNotFound),
            MarkReadOutcome.Closed => Problems.Conflict(OnlyOpenAlerts),
            _ => TypedResults.NoContent(),
        };

    private static async Task<Ok<ReadAllResult>> MarkAllReadAsync(AlertStore store, CurrentUser user, TimeProvider time, CancellationToken ct) =>
        TypedResults.Ok(new ReadAllResult(await store.MarkAllReadAsync(user.Username, time.GetUtcNow(), ct)));

    private static AlertItem ToItem(AlertRow a)
    {
        using var payload = JsonDocument.Parse(a.Payload);
        return new AlertItem(
            a.Id, a.Rule, a.Severity, a.Band, a.TargetDate, a.LicenseId, a.PersonId, a.AssetId, payload.RootElement.Clone(),
            a.OpenedAt, a.LastSeenAt, a.ClosedAt, a.CloseReason, a.IsRead);
    }
}
