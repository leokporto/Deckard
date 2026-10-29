namespace Deckard.Infrastructure.Data;

public enum WriteOutcome
{
    Ok,
    NotFound,
    Conflict,
}

/// <summary>
/// Result of a write that can fail on a business rule: the endpoint turns it into a typed result.
/// </summary>
public sealed record WriteResult(WriteOutcome Outcome, string? Message = null, long Id = 0)
{
    public static WriteResult Ok(long id) => new(WriteOutcome.Ok, Id: id);

    public static readonly WriteResult NotFound = new(WriteOutcome.NotFound);

    public static WriteResult Conflict(string message) => new(WriteOutcome.Conflict, message);
}
