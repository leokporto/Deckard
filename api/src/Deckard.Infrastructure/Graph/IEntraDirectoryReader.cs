using Deckard.Core.Sync;

namespace Deckard.Infrastructure.Graph;

/// <summary>
/// Reads member accounts from Entra ID. The only interface in the domain: the external boundary
/// replaced in tests.
/// </summary>
public interface IEntraDirectoryReader
{
    Task<IReadOnlyList<EntraUser>> ListMemberUsersAsync(CancellationToken cancellationToken);
}
