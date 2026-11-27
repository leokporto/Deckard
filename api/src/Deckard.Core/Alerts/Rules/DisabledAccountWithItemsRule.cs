namespace Deckard.Core.Alerts.Rules;

/// <summary>
/// FR-016: an account disabled in Entra ID, not offboarded and without an open offboarding, that still has
/// items — typically the contractor who disabled the account while nobody collected the rest.
/// </summary>
public static class DisabledAccountWithItemsRule
{
    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<PersonCandidate> people) =>
        people
            .Where(p => p.AccountDisabled && p.OffboardedOn is null && !p.HasOpenOffboarding && p.Items.Count > 0)
            .Select(p => DetectedAlert.Create(
                AlertRule.DisabledAccountWithItems, AlertSeverity.Critical, AlertEntity.Person(p.PersonId),
                new DisabledAccountPayload(p.Name, p.Items.Select(i => new PersonItemRef(i.Kind, i.Id, i.Name)).ToList()),
                personId: p.PersonId))
            .ToList();
}
