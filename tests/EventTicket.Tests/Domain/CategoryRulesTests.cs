using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class CategoryRulesTests
{
    [Theory]
    [InlineData("  Software  ", "Software")]
    [InlineData("Music", "Music")]
    [InlineData("\tBusiness\n", "Business")]
    public void Surrounding_space_is_not_part_of_the_name(string input, string expected) =>
        Assert.Equal(expected, CategoryRules.Normalize(input));

    [Fact]
    public void Casing_is_kept_as_the_author_typed_it()
    {
        // Normalising to lower case would put "software" on a badge; only the comparison
        // ignores case, not the stored value.
        Assert.Equal("Software", CategoryRules.Normalize("Software"));
    }

    [Theory]
    [InlineData("Software", "software", true)]
    [InlineData("Software", "  SOFTWARE  ", true)]
    [InlineData("Software", "Software Engineering", false)]
    [InlineData("Music", "Business", false)]
    public void Two_names_are_the_same_entry_when_only_case_or_space_differs(
        string left,
        string right,
        bool expected) =>
        Assert.Equal(expected, CategoryRules.NameEquals(left, right));
}
