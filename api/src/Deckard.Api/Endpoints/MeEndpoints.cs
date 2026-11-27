using Deckard.Api.Auth;
using Deckard.Api.Contracts;
using Deckard.Api.Validation;
using Deckard.Infrastructure.Data;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Deckard.Api.Endpoints;

public static class MeEndpoints
{
    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        // Authenticated only (no role): the no-access screen needs the account name (FR-003).
        // Reads the token only, never the database.
        app.MapGet("/api/me", Ok<MeResponse> (CurrentUser user) =>
            TypedResults.Ok(new MeResponse(user.Name, user.Username, user.Roles)));

        // The caller's own preferences (feature 006): Admin or Viewer, always keyed by the token's oid, never by
        // an id from the client (constitution X, 3.0.1).
        var preferences = app.MapGroup("/api/me/preferences").RequireAuthorization(Policies.Reader);
        preferences.MapGet("/", GetPreferencesAsync);
        preferences.MapPut("/", UpdatePreferencesAsync).WithValidation<UpdatePreferenceRequest>();

        return app;
    }

    private static async Task<Ok<PreferenceResponse>> GetPreferencesAsync(
        UserPreferenceStore store, CurrentUser user, CancellationToken ct) =>
        TypedResults.Ok(new PreferenceResponse(await store.GetThemeAsync(user.ObjectId, ct)));

    private static async Task<Results<Ok<PreferenceResponse>, ValidationProblem>> UpdatePreferencesAsync(
        UpdatePreferenceRequest request, UserPreferenceStore store, CurrentUser user, TimeProvider time, CancellationToken ct)
    {
        var theme = request.Theme!;
        await store.SetThemeAsync(user.ObjectId, theme, user.Username, time.GetUtcNow(), ct);
        return TypedResults.Ok(new PreferenceResponse(theme));
    }
}
