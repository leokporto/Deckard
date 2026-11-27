namespace Deckard.Core.Alerts.Rules;

/// <summary>
/// FR-016a: an offboarded person who has items again (e.g. Microsoft 365 reopened by the sync because it is
/// still assigned in Entra ID), enabled or disabled in Entra. FR-016 never applies to them.
/// </summary>
public static class OffboardedWithItemsRule
{
    public static IReadOnlyList<DetectedAlert> Detect(IEnumerable<PersonCandidate> people) =>
        people
            .Where(p => p.OffboardedOn is not null && p.Items.Count > 0)
            .Select(p => DetectedAlert.Create(
                AlertRule.OffboardedWithItems, AlertSeverity.Critical, AlertEntity.Person(p.PersonId),
                new OffboardedPayload(p.Name, p.OffboardedOn!.Value, p.Items),
                personId: p.PersonId))
            .ToList();
}
