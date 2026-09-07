using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

/// <summary>
/// The shipped category vocabulary (ADR-0020 §8) and the slug that identifies it (ADR-0208).
///
/// The slugs are not decoration: a screen resolves `category.{slug}` for its label, and the
/// discovery panel's icon and the ticket's scene should key on them rather than on what a name
/// contains. So a slug changing is a label going missing in six languages, silently - the whole
/// failure `event-status-labels.spec.ts` exists for, one table further out.
/// </summary>
public class CategoryVocabularyTests
{
    [Fact]
    public void Ships_the_ten_categories_the_decision_named()
    {
        Assert.Equal(
            [
                "Stand-up", "Festival", "Concert", "Nature walk", "Theatre",
                "Workshop", "Sports", "Exhibition", "Cinema", "Conference"
            ],
            CategoryVocabulary.All.Select(entry => entry.Name));
    }

    [Fact]
    public void Every_slug_is_distinct()
    {
        // The database says so too - ux_categories_slug is unique where the slug is not null -
        // but a duplicate here would be two categories fighting over one label before any
        // migration ran.
        var slugs = CategoryVocabulary.Slugs.ToList();

        Assert.Equal(slugs.Count, slugs.Distinct().Count());
    }

    [Theory]
    [InlineData("stand-up")]
    [InlineData("nature-walk")]
    [InlineData("conference")]
    public void Known_slugs_are_present(string slug) =>
        Assert.Contains(slug, CategoryVocabulary.Slugs);

    [Fact]
    public void Slugs_are_lower_case_and_hyphenated()
    {
        // They travel into a translation key and a CSS-ish lookup, so a space or a capital in
        // one is a key nobody will think to look for.
        foreach (var slug in CategoryVocabulary.Slugs)
        {
            Assert.Matches("^[a-z]+(-[a-z]+)*$", slug);
        }
    }

    [Fact]
    public void No_slug_is_longer_than_the_column()
    {
        foreach (var slug in CategoryVocabulary.Slugs)
        {
            Assert.True(slug.Length <= CategoryRules.MaxSlugLength, slug);
        }
    }

    [Fact]
    public void Names_stay_inside_the_name_column_too()
    {
        foreach (var (_, name) in CategoryVocabulary.All)
        {
            Assert.True(name.Length <= CategoryRules.MaxNameLength, name);
        }
    }
}
