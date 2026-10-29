using Deckard.Core.People;

namespace Deckard.Core.Sync;

/// <summary>A person as the sync sees it: identity and the fields mirrored from Entra ID.</summary>
public sealed record SyncPerson(
    long Id,
    PersonSource Source,
    Guid? EntraObjectId,
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    bool? AccountEnabled);

/// <summary>New mirrored values for an existing person; <see cref="ConvertFromManual"/> when a contractor got an account.</summary>
public sealed record SyncUpdate(
    long PersonId,
    Guid EntraObjectId,
    string DisplayName,
    string? Email,
    string? JobTitle,
    string? Department,
    bool AccountEnabled,
    bool ConvertFromManual);

public sealed record SyncPlan(IReadOnlyList<EntraUser> Creates, IReadOnlyList<SyncUpdate> Updates, int DisabledCount)
{
    public int CreatedCount => Creates.Count;

    public int UpdatedCount => Updates.Count - DisabledCount;
}

/// <summary>
/// Pure diff between Deckard people and Entra ID accounts (research R5, FR-004a, FR-005, FR-006).
/// Updates only what differs, so a second run with no Entra changes plans nothing.
/// </summary>
public static class EntraSyncPlanner
{
    public static SyncPlan Plan(IReadOnlyCollection<SyncPerson> people, IReadOnlyCollection<EntraUser> users)
    {
        var byObjectId = people.Where(p => p.EntraObjectId is not null).ToDictionary(p => p.EntraObjectId!.Value);
        var byEmail = people
            .Where(p => p.Email is not null)
            .GroupBy(p => Normalize(p.Email!))
            .ToDictionary(g => g.Key, g => g.First());

        var creates = new List<EntraUser>();
        var updates = new List<SyncUpdate>();
        var disabled = 0;
        var seen = new HashSet<long>();

        foreach (var user in users)
        {
            var email = user.Mail ?? user.UserPrincipalName;
            var match = byObjectId.GetValueOrDefault(user.ObjectId) ?? byEmail.GetValueOrDefault(Normalize(email));

            if (match is null)
            {
                // Only licensed accounts become people (FR-004a): leaves out service, room and shared accounts.
                if (user.HasLicense)
                {
                    creates.Add(user);
                }

                continue;
            }

            seen.Add(match.Id);
            var update = new SyncUpdate(match.Id, user.ObjectId, user.DisplayName, email, user.JobTitle, user.Department,
                user.AccountEnabled, ConvertFromManual: match.Source == PersonSource.Manual);
            if (Differs(match, update))
            {
                updates.Add(update);
                if (match.AccountEnabled != false && !user.AccountEnabled)
                {
                    disabled++;
                }
            }
        }

        // Accounts removed from Entra ID are kept and shown as disabled; nobody is deleted.
        foreach (var person in people.Where(p => p.Source == PersonSource.Entra && !seen.Contains(p.Id) && p.AccountEnabled != false))
        {
            updates.Add(new SyncUpdate(person.Id, person.EntraObjectId!.Value, person.DisplayName, person.Email, person.JobTitle,
                person.Department, AccountEnabled: false, ConvertFromManual: false));
            disabled++;
        }

        return new SyncPlan(creates, updates, disabled);
    }

    private static bool Differs(SyncPerson person, SyncUpdate update) =>
        update.ConvertFromManual
        || person.EntraObjectId != update.EntraObjectId
        || person.DisplayName != update.DisplayName
        || person.Email != update.Email
        || person.JobTitle != update.JobTitle
        || person.Department != update.Department
        || person.AccountEnabled != update.AccountEnabled;

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
