using System.Globalization;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

/// <summary>
/// The 81 provinces, and the folding that decides whether two spellings name the same one
/// (ADR-0210).
///
/// The interesting tests here are not "is Ankara in the list". They are the dotted and dotless
/// I: this is ADR-0200's trap in a place where it is worse, because a city name is compared on
/// two sides of a foreign key. A fold that answers differently on a Turkish machine than on a
/// runner means a venue that saves in Ankara and cannot be found in Ankara.
/// </summary>
public class TurkiyeProvincesTests
{
    [Fact]
    public void Ships_all_eighty_one()
    {
        Assert.Equal(81, TurkiyeProvinces.All.Count);
    }

    [Fact]
    public void Plate_codes_run_one_to_eighty_one_with_no_gaps()
    {
        Assert.Equal(
            Enumerable.Range(1, 81),
            TurkiyeProvinces.All.Select(province => province.PlateCode));
    }

    [Fact]
    public void Every_name_and_slug_is_distinct()
    {
        // The database says so too - cities.name is the key and the slug is uniquely indexed -
        // but a duplicate here would be two provinces fighting over one row before any
        // migration ran.
        Assert.Equal(81, TurkiyeProvinces.All.Select(province => province.Name).Distinct().Count());
        Assert.Equal(81, TurkiyeProvinces.All.Select(province => province.Slug).Distinct().Count());
    }

    [Fact]
    public void Every_slug_is_plain_lower_case_ascii()
    {
        // A slug travels into a URL and into a comparison. A Turkish letter in one is a value
        // that matches on one keyboard and not on another.
        foreach (var province in TurkiyeProvinces.All)
        {
            Assert.Matches("^[a-z]+$", province.Slug);
        }
    }

    // --- the dotted and dotless I -----------------------------------------------------------

    [Theory]
    [InlineData("İstanbul")]
    [InlineData("istanbul")]
    [InlineData("ISTANBUL")]
    [InlineData("İSTANBUL")]
    [InlineData("Istanbul")]
    [InlineData("ıstanbul")]
    [InlineData("  İstanbul  ")]
    public void Every_spelling_of_Istanbul_names_the_same_province(string typed)
    {
        // Somebody typing on an English keyboard writes Istanbul; the Ministry writes İstanbul.
        // They mean the same city, so they resolve to the same stored value.
        Assert.True(TurkiyeProvinces.IsProvince(typed));
        Assert.Equal("İstanbul", TurkiyeProvinces.CanonicalName(typed));
    }

    [Theory]
    [InlineData("Isparta")]
    [InlineData("ISPARTA")]
    [InlineData("isparta")]
    [InlineData("ısparta")]
    public void Isparta_survives_the_fold_that_ToLower_would_break(string typed)
    {
        // "ISPARTA".ToLower() is "ısparta" under tr-TR and "isparta" under any other culture.
        // Whichever one the machine picks, half the inputs stop matching - which is exactly
        // what ADR-0200 was written about, one table over.
        Assert.Equal("Isparta", TurkiyeProvinces.CanonicalName(typed));
    }

    [Theory]
    [InlineData("Iğdır")]
    [InlineData("IĞDIR")]
    [InlineData("igdir")]
    [InlineData("İĞDIR")]
    public void Igdir_resolves_however_its_dots_fall(string typed)
    {
        Assert.Equal("Iğdır", TurkiyeProvinces.CanonicalName(typed));
    }

    [Fact]
    public void The_fold_does_not_depend_on_the_ambient_culture()
    {
        // The assembly is pinned to the invariant culture, so this sets tr-TR deliberately:
        // it is the machine every one of us develops on, and the one where a ToLower-based
        // fold would pass every other test in this file and still be wrong.
        var original = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            Assert.Equal("İstanbul", TurkiyeProvinces.CanonicalName("ISTANBUL"));
            Assert.Equal("Isparta", TurkiyeProvinces.CanonicalName("isparta"));
            Assert.Equal("izmir", TurkiyeProvinces.ToSlug("İZMİR"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void The_fold_matches_what_ToLowerInvariant_would_get_wrong()
    {
        // "İstanbul".ToLowerInvariant() is not "istanbul": it is an i followed by U+0307, a
        // combining dot above. The two render identically and are different strings, so a
        // comparison against the slug would fail without ever looking wrong.
        Assert.NotEqual("istanbul", "İstanbul".ToLowerInvariant());
        Assert.Equal("istanbul", TurkiyeProvinces.ToSlug("İstanbul"));
    }

    // --- what is not a province -------------------------------------------------------------

    [Theory]
    [InlineData("Atlantis")]
    [InlineData("advad")]
    [InlineData("Konyaaltı")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Anything_that_names_no_province_is_refused(string? typed)
    {
        // Konyaaltı is a real place and a district of Antalya, not a province. The list is the
        // 81, not "somewhere in Türkiye".
        Assert.False(TurkiyeProvinces.IsProvince(typed));
        Assert.Null(TurkiyeProvinces.CanonicalName(typed));
    }

    [Fact]
    public void The_names_are_offered_in_plate_code_order()
    {
        Assert.Equal("Adana", TurkiyeProvinces.Names[0]);
        Assert.Equal("Zonguldak", TurkiyeProvinces.Names[80]);
        Assert.Equal(81, TurkiyeProvinces.Names.Count);
    }

    [Fact]
    public void Reading_the_derived_lookups_first_still_works()
    {
        // Regression: these were eager static fields, and "All" lives in the generated half of
        // the partial class. The order initialisers run in across the files of one partial
        // class is the compiler's business, and it built the index from a null list - a
        // TypeInitializationException on the first venue write, from a file nobody had edited.
        Assert.True(TurkiyeProvinces.IsProvince("Ankara"));
    }
}
