using Deckard.Core.Sync;

namespace Deckard.Infrastructure.Graph;

/// <summary>
/// Reads member accounts and subscribed Microsoft 365 plans from Entra ID. The only interface in the domain:
/// the external boundary replaced in tests. Read only (constitution IV).
/// </summary>
public interface IEntraDirectoryReader
{
    Task<IReadOnlyList<EntraUser>> ListMemberUsersAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<EntraSku>> ListSubscribedSkusAsync(CancellationToken cancellationToken);
}
