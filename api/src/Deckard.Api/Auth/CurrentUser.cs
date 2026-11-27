using System.Security.Claims;

namespace Deckard.Api.Auth;

/// <summary>
/// The signed-in user. <see cref="Username"/> (UPN) is the author recorded on every write.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    // v2 access tokens carry preferred_username; v1 tokens (the default for a new app registration)
    // carry upn / unique_name instead.
    public string Username =>
        Find("preferred_username") ?? Find("upn") ?? Find("unique_name") ?? Find("oid")
        ?? throw new InvalidOperationException("The authenticated user has no username claim.");

    public string Name => Find("name") ?? Username;

    /// <summary>
    /// Entra's immutable object id (claim "oid"; inbound claim mapping is off). Identifies the user for their own
    /// preferences, unlike the username or e-mail, which can change (feature 006, research R2).
    /// </summary>
    public Guid ObjectId =>
        Guid.TryParse(Find("oid"), out var oid)
            ? oid
            : throw new InvalidOperationException("The authenticated user has no valid oid claim.");

    public IReadOnlyList<string> Roles =>
        new[] { "Admin", "Viewer" }.Where(Principal.IsInRole).ToList();

    private string? Find(string claimType) => Principal.FindFirst(claimType)?.Value;
}
