namespace Deckard.Api.Contracts;

public sealed record HealthResponse(string Status);

public sealed record MeResponse(string Name, string Username, IReadOnlyList<string> Roles);
