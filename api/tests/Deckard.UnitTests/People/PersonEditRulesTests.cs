using Deckard.Core.People;
using Shouldly;

namespace Deckard.UnitTests.People;

public class PersonEditRulesTests
{
    private static readonly PersonFields Current = new("Maria Silva", "maria@spin.com", "Analista", "TI", "1111", "nota");

    [Fact]
    public void Entra_person_accepts_notes_change() =>
        PersonEditRules.CheckUpdate(PersonSource.Entra, Current, Current with { Notes = "outra nota" }).ShouldBeNull();

    [Fact]
    public void Entra_person_ignores_whitespace_only_differences() =>
        PersonEditRules.CheckUpdate(PersonSource.Entra, Current, Current with { Email = " maria@spin.com " }).ShouldBeNull();

    public static TheoryData<PersonFields> MirroredChanges => new()
    {
        Current with { DisplayName = "Maria S." },
        Current with { Email = "outra@spin.com" },
        Current with { JobTitle = "Gerente" },
        Current with { Department = "Engenharia" },
        Current with { Phone = "2222" },
    };

    [Theory]
    [MemberData(nameof(MirroredChanges))]
    public void Entra_person_refuses_mirrored_field_changes(PersonFields requested) =>
        PersonEditRules.CheckUpdate(PersonSource.Entra, Current, requested).ShouldBe(PersonEditRules.EntraFieldsReadOnly);

    [Fact]
    public void Manual_person_accepts_every_field() =>
        PersonEditRules.CheckUpdate(
                PersonSource.Manual,
                Current,
                new PersonFields("Outro Nome", "outro@x.com", "Cargo", "Depto", "999", null))
            .ShouldBeNull();

    [Theory]
    [InlineData(PersonSource.Manual, true)]
    [InlineData(PersonSource.Entra, false)]
    public void Only_manual_people_can_be_deactivated_or_reactivated(PersonSource source, bool expected) =>
        PersonEditRules.CanToggleActive(source).ShouldBe(expected);
}
