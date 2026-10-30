using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.Assets;
using Deckard.Core.Time;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class AssetEndpoints
{
    private const string NotFoundDetail = "Ativo não encontrado.";

    public static IEndpointRouteBuilder MapAssetEndpoints(this IEndpointRouteBuilder app)
    {
        var reader = app.MapGroup("/api/assets").RequireAuthorization(Policies.Reader);
        reader.MapGet("/", ListAsync);
        reader.MapGet("/{id:long}", GetAsync);
        reader.MapGet("/{id:long}/timeline", GetTimelineAsync);
        reader.MapGet("/{id:long}/licenses", GetLicensesAsync);

        var admin = app.MapGroup("/api/assets").RequireAuthorization(Policies.Admin);
        admin.MapPost("/", CreateAsync).WithValidation<CreateAssetRequest>();
        admin.MapPut("/{id:long}", UpdateAsync).WithValidation<UpdateAssetRequest>();
        admin.MapPost("/{id:long}/assign", AssignAsync).WithValidation<AssignRequest>();
        admin.MapPost("/{id:long}/transfer", TransferAsync).WithValidation<TransferRequest>();
        admin.MapPost("/{id:long}/return", ReturnAsync).WithValidation<ReturnRequest>();
        admin.MapPost("/{id:long}/status", ChangeStatusAsync).WithValidation<ChangeStatusRequest>();
        admin.MapPost("/{id:long}/correction", CorrectAsync).WithValidation<CorrectionRequest>();
        admin.MapPost("/{id:long}/past-assignments", AddPastAssignmentAsync).WithValidation<PastAssignmentRequest>();

        return app;
    }

    private static async Task<Ok<AssetListItem[]>> ListAsync(AssetStore store, CancellationToken ct)
    {
        var assets = await store.ListAsync(ct);
        return TypedResults.Ok(assets.Select(ToListItem).ToArray());
    }

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>>> GetAsync(long id, AssetStore store, CancellationToken ct)
    {
        var asset = await store.GetAsync(id, ct);
        return asset is null ? NotFound() : TypedResults.Ok(ToDetail(asset));
    }

    /// <summary>Licenses granted to the asset and, for a hosted VM, the host's per-core ones (feature 003, FR-037).</summary>
    private static async Task<Results<Ok<AssetLicenses>, NotFound<ProblemDetails>>> GetLicensesAsync(
        long id, LicenseStore store, CancellationToken ct)
    {
        var licenses = await store.GetForAssetAsync(id, ct);
        return licenses is null ? NotFound() : TypedResults.Ok(LicenseMapping.ToAssetLicenses(licenses));
    }

    private static async Task<Results<Ok<AssetTimelineResponse>, NotFound<ProblemDetails>>> GetTimelineAsync(
        long id, AssetStore store, CancellationToken ct)
    {
        var timeline = await store.GetTimelineAsync(id, ct);
        if (timeline is null)
        {
            return NotFound();
        }

        return TypedResults.Ok(new AssetTimelineResponse(
            timeline.Assignments.Select(a => new TimelineAssignment(a.Id, a.PersonId, a.DisplayName, a.StartDate, a.EndDate, a.EndReason,
                a.Note, a.CreatedBy, a.CreatedAt, a.ClosedBy, a.ClosedAt)).ToList(),
            timeline.StatusChanges.Select(c => new TimelineStatusChange(c.Id, c.FromStatus, c.ToStatus, c.EffectiveDate, c.Note,
                c.CreatedBy, c.CreatedAt)).ToList()));
    }

    private static async Task<Results<Created<AssetDetail>, ValidationProblem, Conflict<ProblemDetails>>> CreateAsync(
        CreateAssetRequest request, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct)
    {
        var fields = new AssetFields(request.AssetTag, request.SerialNumber, request.Manufacturer, request.Model, request.PurchaseDate,
            request.WarrantyEnd, request.Environment, request.CpuCores, request.HostAssetId, request.Notes);
        var result = await store.InsertAsync(request.Type!.Value, fields, calendar.Today, user.Username, ct);
        if (result.Outcome == WriteOutcome.Conflict)
        {
            return Conflict(result.Message!);
        }

        var asset = await store.GetAsync(result.Id, ct);
        return TypedResults.Created($"/api/assets/{result.Id}", ToDetail(asset!));
    }

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> UpdateAsync(
        long id, UpdateAssetRequest request, AssetStore store, CancellationToken ct)
    {
        var current = await store.GetAsync(id, ct);
        if (current is null)
        {
            return NotFound();
        }

        // The type never changes, so the server-only rules are checked against the stored type.
        var errors = new Dictionary<string, string[]>();
        if (!AssetValidation.IsServer(current.Type) && (request.Environment is not null || request.CpuCores is not null))
        {
            errors[request.Environment is not null ? "Environment" : "CpuCores"] = [AssetValidation.ServerFieldsOnly];
        }

        if (current.Type != AssetType.VirtualServer && request.HostAssetId is not null)
        {
            errors["HostAssetId"] = [AssetValidation.HostOnlyForVm];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var fields = new AssetFields(request.AssetTag, request.SerialNumber, request.Manufacturer, request.Model, request.PurchaseDate,
            request.WarrantyEnd, request.Environment, request.CpuCores, request.HostAssetId, request.Notes);
        return await DetailOrErrorAsync(await store.UpdateAsync(id, fields, ct), store, ct);
    }

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> AssignAsync(
        long id, AssignRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(
            await movements.AssignAsync(id, request.PersonId, PeriodRules.Resolve(request.EffectiveDate, calendar.Today), request.Note, user.Username, ct),
            store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> TransferAsync(
        long id, TransferRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(
            await movements.TransferAsync(id, request.PersonId, PeriodRules.Resolve(request.EffectiveDate, calendar.Today), request.Note, user.Username, ct),
            store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> ReturnAsync(
        long id, ReturnRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(
            await movements.ReturnAsync(id, request.TargetStatus ?? AssetStatus.InStock, PeriodRules.Resolve(request.EffectiveDate, calendar.Today),
                request.Note, user.Username, ct),
            store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> ChangeStatusAsync(
        long id, ChangeStatusRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(
            await movements.ChangeStatusAsync(id, request.Status!.Value, PeriodRules.Resolve(request.EffectiveDate, calendar.Today),
                request.Note, user.Username, ct),
            store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> CorrectAsync(
        long id, CorrectionRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(await movements.CorrectAsync(id, request.Note.Trim(), calendar.Today, user.Username, ct), store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> AddPastAssignmentAsync(
        long id, PastAssignmentRequest request, AssetMovements movements, AssetStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(
            await movements.AddPastAssignmentAsync(id, request.PersonId, request.StartDate!.Value, request.EndDate!.Value, request.Note,
                calendar.Today, user.Username, ct),
            store, ct);

    private static async Task<Results<Ok<AssetDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> DetailOrErrorAsync(
        WriteResult result, AssetStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => NotFound(),
            WriteOutcome.Conflict => Conflict(result.Message!),
            _ => TypedResults.Ok(ToDetail((await store.GetAsync(result.Id, ct))!)),
        };

    private static NotFound<ProblemDetails> NotFound() =>
        TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Não encontrado", Detail = NotFoundDetail });

    private static Conflict<ProblemDetails> Conflict(string detail) =>
        TypedResults.Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Conflito", Detail = detail });

    private static CurrentHolder? Holder(AssetRow a) =>
        a.HolderPersonId is { } personId ? new CurrentHolder(personId, a.HolderName!, a.HolderStartDate!.Value) : null;

    private static AssetListItem ToListItem(AssetRow a) =>
        new(a.Id, a.AssetTag, a.Type, a.Status, a.SerialNumber, a.Manufacturer, a.Model, Holder(a));

    private static AssetDetail ToDetail(AssetRow a) =>
        new(a.Id, a.AssetTag, a.Type, a.Status, a.SerialNumber, a.Manufacturer, a.Model, Holder(a),
            a.PurchaseDate, a.WarrantyEnd, a.Environment, a.CpuCores,
            a.HostAssetId is { } hostId ? new AssetRef(hostId, a.HostAssetTag!) : null,
            a.HostedVms.Select(vm => new AssetRef(vm.Id, vm.AssetTag)).ToList(),
            a.Notes, a.CreatedAt, a.UpdatedAt);
}
