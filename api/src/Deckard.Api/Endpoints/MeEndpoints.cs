using Deckard.Api.Auth;
using Deckard.Api.Contracts;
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

        return app;
    }
}
