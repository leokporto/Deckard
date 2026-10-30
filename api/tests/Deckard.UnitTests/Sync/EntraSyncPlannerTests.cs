using Deckard.Core.People;
using Deckard.Core.Sync;
using Shouldly;

namespace Deckard.UnitTests.Sync;

public class EntraSyncPlannerTests
{
    private static readonly Guid AnaId = Guid.NewGuid();

    private static EntraUser Ana(bool licensed = true, bool enabled = true, string jobTitle = "Analista") =>
        new(AnaId, "Ana", "ana@spin.com", "ana@spin.onmicrosoft.com", jobTitle, "TI", enabled, licensed, []);

    private static SyncPerson AnaPerson(bool enabled = true) =>
        new(1, PersonSource.Entra, AnaId, "Ana", "ana@spin.com", "Analista", "TI", enabled);

    [Fact]
    public void Licensed_account_without_person_is_created()
    {
        var plan = EntraSyncPlanner.Plan([], [Ana()]);

        plan.Creates.Single().ObjectId.ShouldBe(AnaId);
        plan.CreatedCount.ShouldBe(1);
    }

    [Fact]
    public void Unlicensed_account_without_person_is_ignored() =>
        EntraSyncPlanner.Plan([], [Ana(licensed: false)]).Creates.ShouldBeEmpty();

    [Fact]
    public void Existing_person_who_lost_licenses_is_still_updated()
    {
        var plan = EntraSyncPlanner.Plan([AnaPerson()], [Ana(licensed: false, jobTitle: "Gerente")]);

        plan.Updates.Single().JobTitle.ShouldBe("Gerente");
        plan.UpdatedCount.ShouldBe(1);
    }

    [Fact]
    public void Equal_fields_produce_no_update()
    {
        var plan = EntraSyncPlanner.Plan([AnaPerson()], [Ana()]);

        plan.Updates.ShouldBeEmpty();
        plan.CreatedCount.ShouldBe(0);
    }

    [Fact]
    public void Disabled_account_disables_the_person()
    {
        var plan = EntraSyncPlanner.Plan([AnaPerson()], [Ana(enabled: false)]);

        plan.Updates.Single().AccountEnabled.ShouldBeFalse();
        plan.DisabledCount.ShouldBe(1);
        plan.UpdatedCount.ShouldBe(0);
    }

    [Fact]
    public void Account_missing_from_Entra_disables_the_person()
    {
        var plan = EntraSyncPlanner.Plan([AnaPerson()], []);

        plan.Updates.Single().AccountEnabled.ShouldBeFalse();
        plan.DisabledCount.ShouldBe(1);
    }

    [Fact]
    public void Already_disabled_missing_account_is_left_alone() =>
        EntraSyncPlanner.Plan([AnaPerson(enabled: false)], []).Updates.ShouldBeEmpty();

    [Fact]
    public void Reenabled_account_enables_the_person()
    {
        var plan = EntraSyncPlanner.Plan([AnaPerson(enabled: false)], [Ana()]);

        plan.Updates.Single().AccountEnabled.ShouldBeTrue();
        plan.UpdatedCount.ShouldBe(1);
        plan.DisabledCount.ShouldBe(0);
    }

    [Fact]
    public void Manual_person_matched_by_normalized_email_becomes_entra()
    {
        var contractor = new SyncPerson(7, PersonSource.Manual, null, "Ana Terceira", " ANA@spin.com ", null, null, null);

        var plan = EntraSyncPlanner.Plan([contractor], [Ana()]);

        var update = plan.Updates.Single();
        update.PersonId.ShouldBe(7);
        update.ConvertFromManual.ShouldBeTrue();
        update.EntraObjectId.ShouldBe(AnaId);
        plan.Creates.ShouldBeEmpty();
    }

    [Fact]
    public void Upn_is_used_when_mail_is_missing()
    {
        var user = Ana() with { Mail = null };

        EntraSyncPlanner.Plan([], [user]).Creates.Single().UserPrincipalName.ShouldBe("ana@spin.onmicrosoft.com");
    }

    [Fact]
    public void Counts_cover_created_updated_and_disabled()
    {
        var bruno = new SyncPerson(2, PersonSource.Entra, Guid.NewGuid(), "Bruno", "bruno@spin.com", null, null, true);
        var carla = new EntraUser(Guid.NewGuid(), "Carla", "carla@spin.com", "carla@spin.com", null, null, true, true, []);

        var plan = EntraSyncPlanner.Plan([AnaPerson(), bruno], [Ana(jobTitle: "Gerente"), carla]);

        plan.CreatedCount.ShouldBe(1);
        plan.UpdatedCount.ShouldBe(1);
        plan.DisabledCount.ShouldBe(1);
    }
}
