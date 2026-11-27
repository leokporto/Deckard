namespace Deckard.Api.Contracts;

public sealed record RoutineAccepted(DateTimeOffset AcceptedAt, string TriggeredBy);

/// <summary>In-memory state of the current run; Running is false once the evaluation has finished.</summary>
public sealed record RoutineStatus(bool Running, DateTimeOffset? StartedAt, string? TriggeredBy);
