using Deckard.Core.Licenses;
using Deckard.Core.Offboarding;
using Shouldly;

namespace Deckard.UnitTests.Offboarding;

public class OffboardingChecklistTests
{
    private static readonly DateOnly Start = new(2026, 1, 10);
    private static readonly DateOnly NextBilling = new(2026, 4, 5);

    private static OpenItems TypicalPerson() => new(
        [new OpenAssignment(10, Start, "NB-0042 · Notebook")],
        [
            new OpenPersonGrant(20, Start, "Claude Team", 200, LicenseBilling.PerSeat, NextBilling, LicenseSource.Manual),
            new OpenPersonGrant(21, Start, "Visual Studio Pro", 201, LicenseBilling.IncludedInPackage, null, LicenseSource.Manual),
        ],
        [new OpenAccess(30, Start, "ERP · joao.silva")],
        [new HeldLicense(40, "Visual Studio Enterprise")]);

    [Fact]
    public void Typical_person_gets_six_tasks()
    {
        var tasks = OffboardingChecklist.MissingTasks(TypicalPerson(), []);

        tasks.Select(t => (t.Kind, t.ItemId)).ShouldBe(
        [
            (OffboardingTaskKind.CollectAsset, 10L),
            (OffboardingTaskKind.RemoveLicense, 20L),
            (OffboardingTaskKind.ReduceSeat, 20L),
            (OffboardingTaskKind.RemoveLicense, 21L),
            (OffboardingTaskKind.RevokeAccess, 30L),
            (OffboardingTaskKind.TransferHolder, 40L),
        ]);
        tasks.Single(t => t.Kind == OffboardingTaskKind.ReduceSeat).DueDate.ShouldBe(NextBilling);
        tasks.Where(t => t.Kind != OffboardingTaskKind.ReduceSeat).ShouldAllBe(t => t.DueDate == null);
    }

    [Fact]
    public void Per_seat_without_next_billing_date_gets_a_reduce_seat_task_without_due_date()
    {
        var items = OpenItems.Empty with
        {
            Grants = [new OpenPersonGrant(20, Start, "Microsoft 365", 200, LicenseBilling.PerSeat, null, LicenseSource.Entra)],
        };

        var reduce = OffboardingChecklist.MissingTasks(items, []).Single(t => t.Kind == OffboardingTaskKind.ReduceSeat);

        reduce.DueDate.ShouldBeNull();
    }

    [Theory]
    [InlineData(LicenseBilling.FixedCost)]
    [InlineData(LicenseBilling.IncludedInPackage)]
    [InlineData(null)]
    public void Other_billings_only_remove_the_license(LicenseBilling? billing)
    {
        var items = OpenItems.Empty with { Grants = [new OpenPersonGrant(20, Start, "X", 200, billing, NextBilling, LicenseSource.Manual)] };

        OffboardingChecklist.MissingTasks(items, []).Select(t => t.Kind).ShouldBe([OffboardingTaskKind.RemoveLicense]);
    }

    [Fact]
    public void Nothing_granted_gives_an_empty_checklist() =>
        OffboardingChecklist.MissingTasks(OpenItems.Empty, []).ShouldBeEmpty();

    [Fact]
    public void Every_item_with_a_task_gives_nothing_new()
    {
        var existing = OffboardingChecklist.Expected(TypicalPerson()).Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList();

        OffboardingChecklist.MissingTasks(TypicalPerson(), existing).ShouldBeEmpty();
    }

    [Fact]
    public void Tasks_of_items_already_closed_are_kept_and_nothing_is_added_for_them()
    {
        // The notebook was returned: it is no longer an open item, but its task already exists.
        var existing = OffboardingChecklist.Expected(TypicalPerson()).Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList();
        var withoutNotebook = TypicalPerson() with { Assignments = [] };

        OffboardingChecklist.MissingTasks(withoutNotebook, existing).ShouldBeEmpty();
    }

    [Fact]
    public void A_new_item_gets_only_its_own_task()
    {
        var existing = OffboardingChecklist.Expected(TypicalPerson()).Select(t => new ExistingTask(t.Kind, t.ItemId)).ToList();
        var withVpn = TypicalPerson() with { Accesses = [new OpenAccess(30, Start, "ERP · joao.silva"), new OpenAccess(31, Start, "VPN · joao")] };

        OffboardingChecklist.MissingTasks(withVpn, existing).ShouldBe([new PlannedTask(OffboardingTaskKind.RevokeAccess, 31, null, "VPN · joao")]);
    }
}
