using Deckard.Core.Access;
using Deckard.Core.People;
using Shouldly;

namespace Deckard.UnitTests.Access;

public class AccessRulesTests
{
    [Fact]
    public void Inactive_system_is_refused() =>
        AccessRules.CheckGrant(systemIsActive: false, PersonSource.Manual, personIsActive: true, personIsOffboarded: false)
            .ShouldBe(AccessRules.InactiveSystem);

    [Fact]
    public void Deactivated_manual_person_is_refused() =>
        AccessRules.CheckGrant(systemIsActive: true, PersonSource.Manual, personIsActive: false, personIsOffboarded: false)
            .ShouldBe(AccessRules.InactivePerson);

    [Fact]
    public void Offboarded_person_is_refused() =>
        AccessRules.CheckGrant(systemIsActive: true, PersonSource.Entra, personIsActive: true, personIsOffboarded: true)
            .ShouldBe(AccessRules.OffboardedPerson);

    [Fact]
    public void Entra_person_disabled_in_the_tenant_is_accepted() =>
        AccessRules.CheckGrant(systemIsActive: true, PersonSource.Entra, personIsActive: false, personIsOffboarded: false)
            .ShouldBeNull();

    [Fact]
    public void Person_with_an_open_offboarding_is_accepted() =>
        // An open offboarding does not make the person offboarded: the person has not left yet.
        AccessRules.CheckGrant(systemIsActive: true, PersonSource.Manual, personIsActive: true, personIsOffboarded: false)
            .ShouldBeNull();

    [Theory]
    [InlineData(0, null)]
    [InlineData(2, AccessRules.HasOpenGrants)]
    public void Deactivation_is_refused_while_accesses_are_open(int openGrants, string? expected) =>
        AccessRules.CheckDeactivate(openGrants).ShouldBe(expected);
}
