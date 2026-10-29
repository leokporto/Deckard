using Deckard.Infrastructure.Data;
using Shouldly;

namespace Deckard.UnitTests.Data;

public class SqlErrorsTests
{
    [Theory]
    [InlineData(1205)]
    [InlineData(10054)]
    public void Transient_numbers_are_retried(int number) =>
        SqlErrors.IsTransientNumber(number).ShouldBeTrue();

    [Theory]
    [InlineData(40613)]
    [InlineData(18456)]
    [InlineData(-2)]
    [InlineData(2601)]
    public void Configuration_timeout_and_constraint_errors_are_not_transient(int number) =>
        SqlErrors.IsTransientNumber(number).ShouldBeFalse();

    [Fact]
    public void Reads_unique_index_name_from_message() =>
        SqlErrors.TryGetConstraintName(
                "Cannot insert duplicate key row in object 'dbo.asset' with unique index 'ux_asset_tag'. The duplicate key value is (NB-001).")
            .ShouldBe("ux_asset_tag");

    [Fact]
    public void Reads_check_constraint_name_from_message() =>
        SqlErrors.TryGetConstraintName(
                "The INSERT statement conflicted with the CHECK constraint \"ck_asset_warranty\". The conflict occurred in database \"deckard\", table \"dbo.asset\".")
            .ShouldBe("ck_asset_warranty");

    [Fact]
    public void Returns_null_when_message_has_no_project_constraint() =>
        SqlErrors.TryGetConstraintName("Violation of PRIMARY KEY constraint 'PK__foo__3213E83F'.").ShouldBeNull();
}
