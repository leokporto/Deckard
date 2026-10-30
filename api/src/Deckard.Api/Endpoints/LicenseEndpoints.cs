using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.Core.Time;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class LicenseEndpoints
{
    private const string LicenseNotFound = "Licença não encontrada.";
    private const string GrantNotFound = "Concessão não encontrada.";

    public static IEndpointRouteBuilder MapLicenseEndpoints(this IEndpointRouteBuilder app)
    {
        var reader = app.MapGroup("/api/licenses").RequireAuthorization(Policies.Reader);
        reader.MapGet("/", ListAsync);
        reader.MapGet("/{id:long}", GetAsync);

        var admin = app.MapGroup("/api/licenses").RequireAuthorization(Policies.Admin);
        admin.MapPost("/", CreateAsync).WithValidation<CreateLicenseRequest>();
        admin.MapPut("/{id:long}", UpdateAsync).WithValidation<UpdateLicenseRequest>();
        admin.MapPost("/{id:long}/deactivate", DeactivateAsync);
        admin.MapPost("/{id:long}/reactivate", ReactivateAsync);
        admin.MapPost("/{id:long}/grants", GrantAsync).WithValidation<GrantRequest>();

        var grants = app.MapGroup("/api/license-grants").RequireAuthorization(Policies.Admin);
        grants.MapPost("/{grantId:long}/end", EndGrantAsync).WithValidation<EndGrantRequest>();
        grants.MapPost("/{grantId:long}/correction", CorrectGrantAsync).WithValidation<GrantCorrectionRequest>();

        return app;
    }

    private static async Task<Ok<LicenseListItem[]>> ListAsync(LicenseStore store, CancellationToken ct)
    {
        var licenses = await store.ListAsync(ct);
        return TypedResults.Ok(licenses.Select(LicenseMapping.ToListItem).ToArray());
    }

    private static async Task<Results<Ok<LicenseDetail>, NotFound<ProblemDetails>>> GetAsync(long id, LicenseStore store, CancellationToken ct)
    {
        var license = await store.GetAsync(id, ct);
        return license is null ? NotFound(LicenseNotFound) : TypedResults.Ok(LicenseMapping.ToDetail(license));
    }

    private static async Task<Results<Created<LicenseDetail>, ValidationProblem, Conflict<ProblemDetails>>> CreateAsync(
        CreateLicenseRequest request, LicenseStore store, CancellationToken ct)
    {
        var fields = new LicenseFields(request.ParentId, request.Name, request.Vendor, request.Metric, request.Quantity, request.Origin,
            request.Billing, request.StartDate, request.EndDate, request.NextBillingDate, request.Cost, request.CostPeriod, request.Contract,
            request.PortalUrl, request.HolderPersonId, request.DevTestOnly, request.Notes);
        var result = await store.InsertAsync(request.Kind!.Value, fields, ct);
        if (result.Outcome == WriteOutcome.Conflict)
        {
            return Conflict(result.Message!);
        }

        var license = await store.GetAsync(result.Id, ct);
        return TypedResults.Created($"/api/licenses/{result.Id}", LicenseMapping.ToDetail(license!));
    }

    private static async Task<Results<Ok<LicenseDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> UpdateAsync(
        long id, UpdateLicenseRequest request, LicenseStore store, CancellationToken ct)
    {
        var current = await store.GetRowAsync(id, ct);
        if (current is null)
        {
            return NotFound(LicenseNotFound);
        }

        // The kind and the source never change, so the rules that depend on them are checked against the stored license.
        var errors = new Dictionary<string, string[]>();
        if (current.Kind == LicenseKind.Package)
        {
            if (request.Metric is not null) errors["Metric"] = [LicenseValidation.PackageFields];
            if (request.Quantity is not null) errors["Quantity"] = [LicenseValidation.PackageFields];
        }
        else if (request.Metric is null)
        {
            errors["Metric"] = ["A métrica é obrigatória."];
        }
        else if (request.Metric != LicenseMetric.Shared && request.Quantity is null)
        {
            errors["Quantity"] = [LicenseValidation.QuantityRequired];
        }

        if (current.Source == LicenseSource.Manual && request.Billing == LicenseBilling.PerSeat && request.NextBillingDate is null)
        {
            errors["NextBillingDate"] = [LicenseValidation.PerSeatNeedsNextBilling];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var fields = new LicenseFields(request.ParentId, request.Name, request.Vendor, request.Metric, request.Quantity, request.Origin,
            request.Billing, request.StartDate, request.EndDate, request.NextBillingDate, request.Cost, request.CostPeriod, request.Contract,
            request.PortalUrl, request.HolderPersonId, request.DevTestOnly, request.Notes);
        return await DetailOrErrorAsync(await store.UpdateAsync(id, fields, ct), store, ct);
    }

    private static async Task<Results<Ok<LicenseDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> DeactivateAsync(
        long id, LicenseStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await DetailOrErrorAsync(await store.DeactivateAsync(id, calendar.Today, user.Username, ct), store, ct);

    private static async Task<Results<Ok<LicenseDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> ReactivateAsync(
        long id, LicenseStore store, CancellationToken ct) =>
        await DetailOrErrorAsync(await store.ReactivateAsync(id, ct), store, ct);

    private static async Task<Results<Created<LicenseGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> GrantAsync(
        long id, GrantRequest request, LicenseStore store, LicenseGrants grants, BusinessCalendar calendar, CurrentUser user, CancellationToken ct)
    {
        var license = await store.GetRowAsync(id, ct);
        if (license is null)
        {
            return NotFound(LicenseNotFound);
        }

        // Units depend on the stored metric (per core only); a package has no metric and is refused by the rules.
        if (license.Metric is { } metric && LicenseRules.CheckUnits(metric, request.Units) is { } unitsRefusal)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["Units"] = [unitsRefusal] });
        }

        var result = await grants.GrantAsync(id, request.PersonId, request.AssetId, request.Units,
            PeriodRules.Resolve(request.StartDate, calendar.Today), request.Note, user.Username, ct);
        return result.Outcome switch
        {
            WriteOutcome.NotFound => NotFound(LicenseNotFound),
            WriteOutcome.Conflict => Conflict(result.Message!),
            _ => TypedResults.Created($"/api/licenses/{id}", LicenseMapping.ToGrant((await store.GetGrantAsync(result.Id, ct))!)),
        };
    }

    private static async Task<Results<Ok<LicenseGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> EndGrantAsync(
        long grantId, EndGrantRequest request, LicenseGrants grants, LicenseStore store, BusinessCalendar calendar, CurrentUser user, CancellationToken ct) =>
        await GrantOrErrorAsync(
            await grants.EndAsync(grantId, PeriodRules.Resolve(request.EndDate, calendar.Today), request.Note, user.Username, ct), store, ct);

    private static async Task<Results<Ok<LicenseGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> CorrectGrantAsync(
        long grantId, GrantCorrectionRequest request, LicenseGrants grants, LicenseStore store, CurrentUser user, CancellationToken ct) =>
        await GrantOrErrorAsync(await grants.CorrectAsync(grantId, request.Note.Trim(), user.Username, ct), store, ct);

    private static async Task<Results<Ok<LicenseDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> DetailOrErrorAsync(
        WriteResult result, LicenseStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => NotFound(LicenseNotFound),
            WriteOutcome.Conflict => Conflict(result.Message!),
            _ => TypedResults.Ok(LicenseMapping.ToDetail((await store.GetAsync(result.Id, ct))!)),
        };

    private static async Task<Results<Ok<LicenseGrantResponse>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> GrantOrErrorAsync(
        WriteResult result, LicenseStore store, CancellationToken ct) =>
        result.Outcome switch
        {
            WriteOutcome.NotFound => NotFound(GrantNotFound),
            WriteOutcome.Conflict => Conflict(result.Message!),
            _ => TypedResults.Ok(LicenseMapping.ToGrant((await store.GetGrantAsync(result.Id, ct))!)),
        };

    private static NotFound<ProblemDetails> NotFound(string detail) =>
        TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Não encontrado", Detail = detail });

    private static Conflict<ProblemDetails> Conflict(string detail) =>
        TypedResults.Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Conflito", Detail = detail });
}

/// <summary>Row → contract mapping shared by the license, person and asset endpoints.</summary>
internal static class LicenseMapping
{
    public static LicenseUsage ToUsage(LicenseRow l) =>
        new(l.Consumed, l.Available, l.EffectiveEndDate, l.EndDateInherited, l.OverAllocated, l.UnassignedPaidSeats);

    public static LicenseListItem ToListItem(LicenseRow l) =>
        new(l.Id, l.Kind, l.ParentId, l.Name, l.Vendor, l.Metric, l.Quantity, l.Origin, l.Billing, l.NextBillingDate, l.DevTestOnly,
            l.IsActive, l.Source, ToUsage(l));

    public static LicenseGrantResponse ToGrant(LicenseGrantRow g) =>
        new(g.Id, g.LicenseId, g.LicenseName, new GrantTarget(g.PersonId, g.AssetId, g.TargetName), g.Units, g.Source, g.StartDate,
            g.EndDate, g.EndReason, g.Note, g.CreatedBy, g.CreatedAt, g.ClosedBy, g.ClosedAt);

    public static PersonLicenses ToPersonLicenses(PersonLicensesRow r) =>
        new(r.Open.Select(ToGrant).ToList(),
            r.Past.Select(ToGrant).ToList(),
            r.Held.Select(h => new HeldLicense(ToListItem(h.License), h.OpenGrants.Select(ToGrant).ToList())).ToList());

    public static AssetLicenses ToAssetLicenses(AssetLicensesRow r) =>
        new(r.Open.Select(g => new AssetLicenseGrant(g.Id, g.LicenseId, g.LicenseName, new GrantTarget(g.PersonId, g.AssetId, g.TargetName),
                g.Units, g.Source, g.StartDate, g.EndDate, g.EndReason, g.Note, g.CreatedBy, g.CreatedAt, g.ClosedBy, g.ClosedAt,
                g.LicenseDevTestOnly, g.LicenseMetric)).ToList(),
            r.Past.Select(ToGrant).ToList(),
            r.CoveredByHost is { } c ? new CoveredByHost(new HostRef(c.HostId, c.HostAssetTag), c.Grants.Select(ToGrant).ToList()) : null);

    public static LicenseDetail ToDetail(LicenseDetailRow d)
    {
        var l = d.License;
        return new LicenseDetail(
            l.Id, l.Kind, l.ParentId, l.Name, l.Vendor, l.Metric, l.Quantity, l.Origin, l.Billing, l.NextBillingDate, l.DevTestOnly,
            l.IsActive, l.Source, ToUsage(l), l.StartDate, l.EndDate, l.Cost, l.CostPeriod, l.Contract, l.PortalUrl,
            l.HolderPersonId is { } holderId ? new LicenseHolder(holderId, l.HolderName!) : null,
            l.Notes, l.SkuPartNumber,
            l.ParentId is { } parentId ? new LicenseRef(parentId, l.ParentName!) : null,
            d.Children.Select(c => new LicenseChild(ToListItem(c.License), c.OpenGrants.Select(ToGrant).ToList())).ToList(),
            d.OpenGrants.Select(ToGrant).ToList(),
            d.ClosedGrants.Select(ToGrant).ToList(),
            l.CreatedAt,
            l.UpdatedAt);
    }
}
