using System.Text.Json;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventTicket.Tests.Domain;

/// <summary>
/// The province list exists in three places, and this is what stops them coming apart.
///
/// <c>data/turkiye-provinces.json</c> is the source; <c>TurkiyeProvinces.Generated.cs</c> is
/// produced from it; the <c>cities</c> table is seeded from that. Two of those three are files
/// somebody could edit by hand, and nothing about C# or SQL would object - the same shape as
/// <c>Nationality</c> against <c>NationalityOrder</c> in #117, where one list was an enum and
/// the other a string array and the compiler had nothing to say while they drifted.
///
/// #100's guard was written after Eren said the label-key version of this would happen a third
/// time. It did. This is the same guard one table further out.
///
/// Every failure here names the province, because "expected 81, found 80" sends somebody
/// counting rows.
/// </summary>
public class ProvinceListDriftTests
{
    private sealed record SourceProvince(int PlateCode, string Name, string Slug);

    private static IReadOnlyList<SourceProvince> ReadSource()
    {
        // Copied beside the test assembly by the csproj, so this reads the same bytes the
        // generator did rather than a second copy that could be edited to agree with the code.
        var path = Path.Combine(AppContext.BaseDirectory, "turkiye-provinces.json");

        Assert.True(File.Exists(path), $"the province source was not copied to {path}");

        using var document = JsonDocument.Parse(File.ReadAllText(path));

        return
        [
            .. document.RootElement.GetProperty("provinces").EnumerateArray().Select(element =>
                new SourceProvince(
                    element.GetProperty("plateCode").GetInt32(),
                    element.GetProperty("name").GetString()!,
                    element.GetProperty("slug").GetString()!))
        ];
    }

    [Fact]
    public void The_generated_list_is_exactly_the_source()
    {
        var source = ReadSource();

        var missing = source
            .Where(province => !TurkiyeProvinces.All.Any(generated =>
                generated.PlateCode == province.PlateCode
                && generated.Name == province.Name
                && generated.Slug == province.Slug))
            .Select(province => $"{province.PlateCode} {province.Name} ({province.Slug})")
            .ToList();

        var extra = TurkiyeProvinces.All
            .Where(generated => !source.Any(province =>
                province.PlateCode == generated.PlateCode
                && province.Name == generated.Name
                && province.Slug == generated.Slug))
            .Select(generated => $"{generated.PlateCode} {generated.Name} ({generated.Slug})")
            .ToList();

        Assert.True(
            missing.Count == 0 && extra.Count == 0,
            $"the generated list has drifted from data/turkiye-provinces.json - run "
            + $"`node tools/provinces.mjs --write`.{Environment.NewLine}"
            + $"  in the source but not generated: {Format(missing)}{Environment.NewLine}"
            + $"  generated but not in the source: {Format(extra)}");
    }

    [Fact]
    public void The_source_still_holds_all_eighty_one()
    {
        var source = ReadSource();

        Assert.Equal(81, source.Count);
        Assert.Equal(Enumerable.Range(1, 81), source.Select(province => province.PlateCode));
    }

    [Fact]
    public async Task The_seed_puts_the_whole_list_in_the_table()
    {
        await using var context = TestDatabase.Create();

        await SeedCities(context);

        var seeded = await context.Cities
            .OrderBy(city => city.PlateCode)
            .Select(city => new SourceProvince(city.PlateCode, city.Name, city.Slug))
            .ToListAsync();

        var expected = TurkiyeProvinces.All
            .Select(province => new SourceProvince(province.PlateCode, province.Name, province.Slug))
            .ToList();

        var missing = expected.Except(seeded).Select(Describe).ToList();
        var extra = seeded.Except(expected).Select(Describe).ToList();

        Assert.True(
            missing.Count == 0 && extra.Count == 0,
            $"the seeded cities have drifted from the code list.{Environment.NewLine}"
            + $"  in the list but not seeded: {Format(missing)}{Environment.NewLine}"
            + $"  seeded but not in the list: {Format(extra)}");
    }

    [Fact]
    public async Task Every_seeded_city_is_a_value_the_validator_would_accept()
    {
        // The table is what the foreign key enforces and the code list is what the validator
        // reads. A row the validator would refuse is a venue that cannot be saved into a city
        // the database is perfectly happy to hold.
        await using var context = TestDatabase.Create();

        await SeedCities(context);

        foreach (var city in await context.Cities.ToListAsync())
        {
            Assert.True(
                TurkiyeProvinces.IsProvince(city.Name),
                $"the cities table holds {city.Name}, which the validator would refuse");

            Assert.Equal(city.Name, TurkiyeProvinces.CanonicalName(city.Name));
        }
    }

    [Fact]
    public void Names_and_slugs_are_unique_and_the_slug_really_is_the_folded_name()
    {
        foreach (var province in TurkiyeProvinces.All)
        {
            Assert.Equal(province.Slug, TurkiyeProvinces.ToSlug(province.Name));
        }

        var duplicateNames = TurkiyeProvinces.All
            .GroupBy(province => province.Name)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        var duplicateSlugs = TurkiyeProvinces.All
            .GroupBy(province => province.Slug)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        Assert.True(duplicateNames.Count == 0, $"duplicate province names: {Format(duplicateNames)}");
        Assert.True(duplicateSlugs.Count == 0, $"duplicate province slugs: {Format(duplicateSlugs)}");
    }

    private static async Task SeedCities(ApplicationDbContext context)
    {
        // The same projection DatabaseSeeder makes. Calling the seeder itself would drag in a
        // password hasher and four other tables to test one of them.
        context.Cities.AddRange(TurkiyeProvinces.All.Select(province => new City
        {
            Name = province.Name,
            PlateCode = province.PlateCode,
            Slug = province.Slug
        }));

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    private static string Describe(SourceProvince province) =>
        $"{province.PlateCode} {province.Name} ({province.Slug})";

    private static string Format(IReadOnlyCollection<string> items) =>
        items.Count == 0 ? "none" : string.Join(", ", items);
}
