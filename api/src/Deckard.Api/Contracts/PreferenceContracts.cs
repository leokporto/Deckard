namespace Deckard.Api.Contracts;

/// <summary>The caller's own preferences (feature 006). Theme "light" | "dark", or null: never chose.</summary>
public sealed record PreferenceResponse(string? Theme);

public sealed record UpdatePreferenceRequest(string? Theme);
