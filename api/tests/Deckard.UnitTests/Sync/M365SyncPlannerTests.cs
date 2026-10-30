using Deckard.Core.Sync;
using Shouldly;

namespace Deckard.UnitTests.Sync;

public class M365SyncPlannerTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);
    private static readonly Guid SpbId = Guid.NewGuid();
    private static readonly Guid BasicId = Guid.NewGuid();
    private static readonly Guid AnaObjectId = Guid.NewGuid();
    private static readonly Guid BrunoObjectId = Guid.NewGuid();
    private const long AnaPersonId = 1;
    private const long BrunoPersonId = 2;

    private static readonly EntraSku Spb = new(SpbId, "SPB", 10);
    private static readonly EntraSku Basic = new(BasicId, "O365_BUSINESS_ESSENTIALS", 5);

    private static readonly Dictionary<Guid, long> People = new() { [AnaObjectId] = AnaPersonId, [BrunoObjectId] = BrunoPersonId };

    private static EntraUser User(Guid objectId, params Guid[] skus) =>
        new(objectId, "Pessoa", null, "pessoa@spin.com", null, null, true, skus.Length > 0, skus);

    private static SyncLicense SpbLicense(int quantity = 10, bool isActive = true) =>
        new(100, "SPB", SkuNames.NameFor("SPB"), quantity, isActive);

    private static M365SyncPlan Plan(
        IReadOnlyCollection<EntraSku> skus,
        IReadOnlyCollection<EntraUser> users,
        IReadOnlyCollection<SyncLicense>? licenses = null,
        IReadOnlyCollection<SyncGrant>? openGrants = null) =>
        M365SyncPlanner.Plan(skus, users, licenses ?? [], openGrants ?? [], People, Today);

    [Fact]
    public void New_sku_becomes_a_license_with_its_friendly_name_and_quantity()
    {
        var plan = Plan([Spb], []);

        plan.Creates.ShouldBe([new LicenseCreate(SpbId, "SPB", "Microsoft 365 Business Premium", 10)]);
        plan.LicensesCreated.ShouldBe(1);
    }

    [Fact]
    public void Unknown_sku_uses_its_part_number_as_name()
    {
        var plan = Plan([new EntraSku(Guid.NewGuid(), "SOME_NEW_PLAN", 3)], []);

        plan.Creates.Single().Name.ShouldBe("SOME_NEW_PLAN");
    }

    [Fact]
    public void Existing_license_is_updated_only_when_something_differs()
    {
        Plan([Spb], [], [SpbLicense()]).Updates.ShouldBeEmpty();

        var plan = Plan([Spb with { EnabledUnits = 12 }], [], [SpbLicense()]);

        plan.Updates.ShouldBe([new LicenseUpdate(100, "Microsoft 365 Business Premium", 12, IsActive: true)]);
        plan.LicensesUpdated.ShouldBe(1);
        plan.LicensesDeactivated.ShouldBe(0);
    }

    [Fact]
    public void Sku_gone_from_the_tenant_deactivates_the_license_and_ends_its_grants()
    {
        var plan = Plan([], [User(AnaObjectId)], [SpbLicense()], [new SyncGrant(500, 100, AnaPersonId, new DateOnly(2026, 1, 1))]);

        plan.Updates.ShouldBe([new LicenseUpdate(100, "Microsoft 365 Business Premium", 10, IsActive: false)]);
        plan.LicensesDeactivated.ShouldBe(1);
        plan.LicensesUpdated.ShouldBe(0);
        plan.Closes.ShouldBe([new GrantClose(500, Today)]);
    }

    [Fact]
    public void Sku_back_in_the_tenant_reactivates_the_license()
    {
        var plan = Plan([Spb], [], [SpbLicense(isActive: false)]);

        plan.Updates.ShouldBe([new LicenseUpdate(100, "Microsoft 365 Business Premium", 10, IsActive: true)]);
        plan.LicensesUpdated.ShouldBe(1);
    }

    [Fact]
    public void Person_with_a_new_plan_gets_a_grant()
    {
        var plan = Plan([Spb], [User(AnaObjectId, SpbId)], [SpbLicense()]);

        plan.Opens.ShouldBe([new GrantOpen("SPB", AnaPersonId)]);
        plan.GrantsOpened.ShouldBe(1);
    }

    [Fact]
    public void Grant_opens_for_a_license_created_in_the_same_run()
    {
        var plan = Plan([Spb], [User(AnaObjectId, SpbId)]);

        plan.Creates.Count.ShouldBe(1);
        plan.Opens.ShouldBe([new GrantOpen("SPB", AnaPersonId)]);
    }

    [Fact]
    public void Person_who_lost_the_plan_has_the_grant_ended()
    {
        var plan = Plan([Spb], [User(AnaObjectId)], [SpbLicense()], [new SyncGrant(500, 100, AnaPersonId, new DateOnly(2026, 1, 1))]);

        plan.Closes.ShouldBe([new GrantClose(500, Today)]);
        plan.GrantsClosed.ShouldBe(1);
    }

    [Fact]
    public void Grant_opened_today_and_removed_today_ends_on_its_start() =>
        Plan([Spb], [User(AnaObjectId)], [SpbLicense()], [new SyncGrant(500, 100, AnaPersonId, Today)])
            .Closes.ShouldBe([new GrantClose(500, Today)]);

    [Fact]
    public void Accounts_that_are_not_people_and_unknown_skus_are_ignored()
    {
        var plan = Plan([Spb], [User(Guid.NewGuid(), SpbId), User(AnaObjectId, Guid.NewGuid())], [SpbLicense()]);

        plan.Opens.ShouldBeEmpty();
        plan.Closes.ShouldBeEmpty();
    }

    [Fact]
    public void Plan_given_again_opens_a_new_grant()
    {
        // The ended grant is not in the open grants, so the person simply gets a new one.
        var plan = Plan([Spb], [User(AnaObjectId, SpbId)], [SpbLicense()], []);

        plan.Opens.ShouldBe([new GrantOpen("SPB", AnaPersonId)]);
    }

    [Fact]
    public void Second_run_with_the_same_input_plans_nothing()
    {
        var users = new[] { User(AnaObjectId, SpbId, BasicId), User(BrunoObjectId, SpbId) };
        var first = Plan([Spb, Basic], users);
        first.Creates.Count.ShouldBe(2);
        first.Opens.Count.ShouldBe(3);

        // State after applying the first plan.
        var licenses = new[]
        {
            new SyncLicense(100, "SPB", "Microsoft 365 Business Premium", 10, true),
            new SyncLicense(101, "O365_BUSINESS_ESSENTIALS", "Microsoft 365 Business Basic", 5, true),
        };
        var grants = new[]
        {
            new SyncGrant(1, 100, AnaPersonId, Today),
            new SyncGrant(2, 101, AnaPersonId, Today),
            new SyncGrant(3, 100, BrunoPersonId, Today),
        };

        var second = Plan([Spb, Basic], users, licenses, grants);

        second.IsEmpty.ShouldBeTrue();
        second.LicensesCreated.ShouldBe(0);
        second.LicensesUpdated.ShouldBe(0);
        second.LicensesDeactivated.ShouldBe(0);
        second.GrantsOpened.ShouldBe(0);
        second.GrantsClosed.ShouldBe(0);
    }
}
