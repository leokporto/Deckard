namespace Deckard.Core.Sync;

/// <summary>
/// Snapshot of a member account read from Entra ID (research R5). Never written back (constitution IV).
/// </summary>
public sealed record EntraUser(
    Guid ObjectId,
    string DisplayName,
    string? Mail,
    string UserPrincipalName,
    string? JobTitle,
    string? Department,
    bool AccountEnabled,
    bool HasLicense);
