namespace Deckard.Core.Alerts.Rules;

public enum PersonItemKind
{
    Asset,
    License,
    Access,
}

/// <summary>
/// Something still granted to a person: an open asset assignment, license grant or access. <see cref="Id"/>
/// is the asset, the license or the access system (data-model "Payload por regra"); <see cref="FromEntra"/>
/// marks a Microsoft 365 grant that comes from Entra ID.
/// </summary>
public sealed record PersonItem(PersonItemKind Kind, long Id, string Name, bool FromEntra);

public sealed record PersonItemRef(PersonItemKind Kind, long Id, string Name);

/// <summary>
/// A person disabled in Entra ID or offboarded in Deckard, with what is still granted. Manual people are
/// never "disabled in Entra".
/// </summary>
public sealed record PersonCandidate(
    long PersonId, string Name, bool AccountDisabled, DateOnly? OffboardedOn, bool HasOpenOffboarding, IReadOnlyList<PersonItem> Items);

public sealed record DisabledAccountPayload(string PersonName, IReadOnlyList<PersonItemRef> Items);

public sealed record OffboardedPayload(string PersonName, DateOnly OffboardedOn, IReadOnlyList<PersonItem> Items);
