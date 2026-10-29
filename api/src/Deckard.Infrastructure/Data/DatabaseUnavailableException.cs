namespace Deckard.Infrastructure.Data;

/// <summary>
/// The connection could not be opened after all retries (server down, network, login or missing
/// database). Mapped to HTTP 503 (specs/002-sqlserver-vm research R3).
/// </summary>
public sealed class DatabaseUnavailableException(Exception inner)
    : Exception("The database could not be reached.", inner);
