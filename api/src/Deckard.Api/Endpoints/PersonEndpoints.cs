using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Core.People;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Deckard.Api.Endpoints;

public static class PersonEndpoints
{
    private const string NotFoundDetail = "Pessoa não encontrada.";

    public static IEndpointRouteBuilder MapPersonEndpoints(this IEndpointRouteBuilder app)
    {
        var reader = app.MapGroup("/api/persons").RequireAuthorization(Policies.Reader);
        reader.MapGet("/", ListAsync);
        reader.MapGet("/{id:long}", GetAsync);
        reader.MapGet("/{id:long}/assets", GetAssetsAsync);
        reader.MapGet("/{id:long}/licenses", GetLicensesAsync);
        reader.MapGet("/{id:long}/accesses", GetAccessesAsync);
        reader.MapGet("/{id:long}/offboardings", ListOffboardingsAsync);

        var admin = app.MapGroup("/api/persons").RequireAuthorization(Policies.Admin);
        admin.MapPost("/", CreateAsync).WithValidation<CreatePersonRequest>();
        admin.MapPut("/{id:long}", UpdateAsync).WithValidation<UpdatePersonRequest>();
        admin.MapPost("/{id:long}/deactivate", (long id, PersonStore store, CancellationToken ct) => SetActiveAsync(id, false, store, ct));
        admin.MapPost("/{id:long}/reactivate", (long id, PersonStore store, CancellationToken ct) => SetActiveAsync(id, true, store, ct));
        admin.MapPost("/{id:long}/offboardings", OpenOffboardingAsync);
        admin.MapPost("/{id:long}/reinstate", ReinstateAsync);

        return app;
    }

    private static async Task<Ok<PersonListItem[]>> ListAsync(PersonStore store, CancellationToken ct)
    {
        var people = await store.ListAsync(ct);
        return TypedResults.Ok(people.Select(ToListItem).ToArray());
    }

    private static async Task<Results<Ok<PersonDetail>, NotFound<ProblemDetails>>> GetAsync(long id, PersonStore store, CancellationToken ct)
    {
        var person = await store.GetAsync(id, ct);
        return person is null ? NotFound() : TypedResults.Ok(ToDetail(person));
    }

    /// <summary>Licenses granted to the person and the ones the person holds (feature 003, FR-036).</summary>
    private static async Task<Results<Ok<PersonLicenses>, NotFound<ProblemDetails>>> GetLicensesAsync(
        long id, LicenseStore store, CancellationToken ct)
    {
        var licenses = await store.GetForPersonAsync(id, ct);
        return licenses is null ? NotFound() : TypedResults.Ok(LicenseMapping.ToPersonLicenses(licenses));
    }

    /// <summary>Open and closed accesses of the person (feature 004, FR-008).</summary>
    private static async Task<Results<Ok<AccessGrantResponse[]>, NotFound<ProblemDetails>>> GetAccessesAsync(
        long id, AccessStore store, CancellationToken ct)
    {
        var accesses = await store.ListForPersonAsync(id, ct);
        return accesses is null ? NotFound() : TypedResults.Ok(accesses.Select(AccessMapping.ToGrant).ToArray());
    }

    /// <summary>Open, completed and cancelled offboardings of the person, most recent first (FR-031).</summary>
    private static async Task<Results<Ok<OffboardingSummary[]>, NotFound<ProblemDetails>>> ListOffboardingsAsync(
        long id, OffboardingStore store, CancellationToken ct)
    {
        var offboardings = await store.ListForPersonAsync(id, ct);
        return offboardings is null ? NotFound() : TypedResults.Ok(offboardings.Select(OffboardingMapping.ToSummary).ToArray());
    }

    /// <summary>"Iniciar desligamento": opens the offboarding and generates the checklist, or returns the open one (FR-009).</summary>
    private static async Task<Results<Created<OffboardingDetail>, Ok<OffboardingDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> OpenOffboardingAsync(
        long id, Offboardings writes, OffboardingStore store, CurrentUser user, CancellationToken ct)
    {
        var (result, created) = await writes.OpenAsync(id, user.Username, ct);
        if (result.Outcome == WriteOutcome.NotFound) return NotFound();
        if (result.Outcome == WriteOutcome.Conflict) return Conflict(result.Message!);

        var detail = OffboardingMapping.ToDetail((await store.GetAsync(result.Id, ct))!);
        return created ? TypedResults.Created($"/api/offboardings/{result.Id}", detail) : TypedResults.Ok(detail);
    }

    /// <summary>"Reativar no Deckard" (FR-027): reopens nothing; independent of the Entra account (FR-028).</summary>
    private static async Task<Results<Ok<PersonDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> ReinstateAsync(
        long id, Offboardings writes, PersonStore store, CurrentUser user, CancellationToken ct)
    {
        var result = await writes.ReinstateAsync(id, user.Username, ct);
        return result.Outcome switch
        {
            WriteOutcome.NotFound => NotFound(),
            WriteOutcome.Conflict => Conflict(result.Message!),
            _ => TypedResults.Ok(ToDetail((await store.GetAsync(id, ct))!)),
        };
    }

    private static async Task<Results<Ok<PersonAssetsResponse>, NotFound<ProblemDetails>>> GetAssetsAsync(
        long id, PersonStore store, CancellationToken ct)
    {
        var assets = await store.GetAssetsAsync(id, ct);
        if (assets is null)
        {
            return NotFound();
        }

        return TypedResults.Ok(new PersonAssetsResponse(
            assets.Current.Select(a => new PersonCurrentAsset(a.AssignmentId, a.AssetId, a.AssetTag, a.AssetType, a.Model, a.Status, a.StartDate,
                assets.PreviousHoldersByAsset[a.AssetId]
                    .Select(h => new PreviousHolder(h.PersonId, h.DisplayName, h.StartDate, h.EndDate))
                    .ToList())).ToList(),
            assets.Past.Select(a => new PersonPastAsset(a.AssignmentId, a.AssetId, a.AssetTag, a.AssetType, a.Model, a.StartDate,
                a.EndDate!.Value, a.EndReason!.Value)).ToList()));
    }

    private static async Task<Results<Created<PersonDetail>, ValidationProblem, Conflict<ProblemDetails>>> CreateAsync(
        CreatePersonRequest request, PersonStore store, CancellationToken ct)
    {
        var fields = new PersonFields(request.DisplayName, request.Email, request.JobTitle, request.Department, request.Phone, request.Notes);
        var id = await store.InsertManualAsync(fields, ct);
        var person = await store.GetAsync(id, ct);
        return TypedResults.Created($"/api/persons/{id}", ToDetail(person!));
    }

    private static async Task<Results<Ok<PersonDetail>, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>>> UpdateAsync(
        long id, UpdatePersonRequest request, PersonStore store, CancellationToken ct)
    {
        var person = await store.GetAsync(id, ct);
        if (person is null)
        {
            return NotFound();
        }

        var requested = new PersonFields(request.DisplayName, request.Email, request.JobTitle, request.Department, request.Phone, request.Notes);
        if (PersonEditRules.CheckUpdate(person.Source, person.Fields, requested) is { } refusal)
        {
            return Conflict(refusal);
        }

        // For Entra ID people only the notes change; the mirrored fields keep their synced values.
        var applied = person.Source == PersonSource.Entra ? person.Fields with { Notes = requested.Notes } : requested;
        await store.UpdateAsync(id, applied, ct);
        return TypedResults.Ok(ToDetail((await store.GetAsync(id, ct))!));
    }

    private static async Task<Results<Ok<PersonDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> SetActiveAsync(
        long id, bool isActive, PersonStore store, CancellationToken ct)
    {
        var person = await store.GetAsync(id, ct);
        if (person is null)
        {
            return NotFound();
        }

        if (!PersonEditRules.CanToggleActive(person.Source))
        {
            return Conflict(PersonEditRules.OnlyManualCanToggle);
        }

        await store.SetActiveAsync(id, isActive, ct);
        return TypedResults.Ok(ToDetail((await store.GetAsync(id, ct))!));
    }

    private static NotFound<ProblemDetails> NotFound() =>
        TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Não encontrado", Detail = NotFoundDetail });

    private static Conflict<ProblemDetails> Conflict(string detail) =>
        TypedResults.Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Conflito", Detail = detail });

    private static PersonListItem ToListItem(PersonRow p) =>
        new(p.Id, p.Source, p.DisplayName, p.Email, p.JobTitle, p.Department, p.AccountEnabled, p.IsActive, p.OpenAssetCount,
            p.OffboardedOn, p.OpenOffboardingId is not null);

    internal static PersonDetail ToDetail(PersonRow p) =>
        new(p.Id, p.Source, p.DisplayName, p.Email, p.JobTitle, p.Department, p.AccountEnabled, p.IsActive, p.OpenAssetCount,
            p.Phone, p.Notes, p.EntraObjectId, p.CreatedAt, p.UpdatedAt, p.OffboardedOn, p.OpenOffboardingId is not null, p.OpenOffboardingId);
}
