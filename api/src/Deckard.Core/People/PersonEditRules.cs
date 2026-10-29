namespace Deckard.Core.People;

/// <summary>
/// Editable fields of a person. For Entra ID people only <see cref="Notes"/> can change (FR-008).
/// </summary>
public sealed record PersonFields(
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    string? Phone,
    string? Notes);

public static class PersonEditRules
{
    public const string EntraFieldsReadOnly = "Campos sincronizados do Entra ID não podem ser editados no Deckard.";
    public const string OnlyManualCanToggle = "Somente pessoas cadastradas manualmente podem ser desativadas ou reativadas.";

    /// <summary>
    /// Returns null when the update is allowed, otherwise the pt-BR reason it is refused.
    /// </summary>
    public static string? CheckUpdate(PersonSource source, PersonFields current, PersonFields requested)
    {
        if (source == PersonSource.Manual)
        {
            return null;
        }

        var mirroredChanged =
            !Same(current.DisplayName, requested.DisplayName)
            || !Same(current.Email, requested.Email)
            || !Same(current.JobTitle, requested.JobTitle)
            || !Same(current.Department, requested.Department)
            || !Same(current.Phone, requested.Phone);

        return mirroredChanged ? EntraFieldsReadOnly : null;
    }

    public static bool CanToggleActive(PersonSource source) => source == PersonSource.Manual;

    private static bool Same(string? a, string? b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.Ordinal);

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
