namespace Deckard.Infrastructure.Data;

/// <summary>
/// The connection could not be opened after all retries (dev server down, firewall, login,
/// paused database or exhausted free quota). Mapped to HTTP 503 (research R7, R9).
/// </summary>
public sealed class DatabaseUnavailableException(Exception inner)
    : Exception("The database could not be reached.", inner);
