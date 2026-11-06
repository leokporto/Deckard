using Deckard.Core.People;

namespace Deckard.Core.Access;

/// <summary>
/// Pure access rules (research R7, R8). Each check returns null when allowed, otherwise the pt-BR reason
/// it is refused.
/// </summary>
public static class AccessRules
{
    public const string InactiveSystem = "Sistema desativado não recebe novos acessos.";
    public const string InactivePerson = "Pessoa desativada não pode receber acessos.";
    public const string OffboardedPerson = "Pessoa desligada não pode receber acessos. Reative-a antes.";
    public const string HasOpenGrants = "O sistema tem acessos abertos. Revogue-os antes de desativar.";

    /// <summary>
    /// An Entra person disabled in the tenant still receives accesses (flag, not block), and so does a
    /// person with an open offboarding: only a manual person deactivated in Deckard and a person already
    /// offboarded are refused (FR-007, FR-030).
    /// </summary>
    public static string? CheckGrant(bool systemIsActive, PersonSource personSource, bool personIsActive, bool personIsOffboarded)
    {
        if (!systemIsActive) return InactiveSystem;
        if (personSource == PersonSource.Manual && !personIsActive) return InactivePerson;
        return personIsOffboarded ? OffboardedPerson : null;
    }

    /// <summary>Deactivation never closes accesses in bulk (FR-002, constitution V).</summary>
    public static string? CheckDeactivate(int openGrants) => openGrants > 0 ? HasOpenGrants : null;
}
