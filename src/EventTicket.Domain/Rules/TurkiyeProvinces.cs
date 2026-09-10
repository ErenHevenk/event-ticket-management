using System.Text;

namespace EventTicket.Domain.Rules;

/// <summary>One of the 81 provinces, as the Ministry of the Interior lists them.</summary>
/// <param name="Ordinal">
/// This list's own 1-81 row number, which is what the Ministry's alphabetical list is numbered
/// by. <b>Not a vehicle plate code</b> - that is a different assignment and no source here
/// carries it (#179). Used for a stable order, and for nothing a person reads as a fact.
/// </param>
/// <param name="Name">The display form, and the value stored in <c>venues.city</c>.</param>
/// <param name="Slug">Lower-case ASCII, for matching a typed or URL-supplied value.</param>
public readonly record struct Province(int Ordinal, string Name, string Slug);

/// <summary>
/// The province list, and the only way a city name is compared.
///
/// Reference data the product ships rather than anything a user types, so it has one source -
/// <c>data/turkiye-provinces.json</c> - and <c>TurkiyeProvinces.Generated.cs</c> is produced
/// from it by <c>tools/provinces.mjs</c>. See ADR-0210.
/// </summary>
public static partial class TurkiyeProvinces
{
    /// <summary>
    /// Folding a Turkish city name to its slug, one character at a time.
    ///
    /// <b>Not <c>ToLower()</c> and not <c>ToLowerInvariant()</c></b>, which is the whole point
    /// and the same trap as ADR-0200. Under tr-TR <c>"ISPARTA".ToLower()</c> is <c>"ısparta"</c>
    /// and under the invariant culture <c>"İSTANBUL".ToLowerInvariant()</c> is <c>"i̇stanbul"</c>
    /// - a lower-case i followed by a combining dot, which is not the same string as
    /// <c>"istanbul"</c>. Either one makes the same input match on one machine and miss on
    /// another, which is exactly the failure ADR-0200 was written about.
    ///
    /// This table gives one answer everywhere: both I and İ fold to <c>i</c>, because a person
    /// typing "istanbul" and a person typing "ıstanbul" both mean the same province.
    /// </summary>
    private static readonly Dictionary<char, char> SlugMap = new()
    {
        ['İ'] = 'i', ['I'] = 'i', ['ı'] = 'i',
        ['Ş'] = 's', ['ş'] = 's',
        ['Ğ'] = 'g', ['ğ'] = 'g',
        ['Ü'] = 'u', ['ü'] = 'u',
        ['Ö'] = 'o', ['ö'] = 'o',
        ['Ç'] = 'c', ['ç'] = 'c',
    };

    // Lazy, and not decoration. "All" lives in the generated half of this partial class, and
    // the order static field initialisers run in across the files of one partial class is the
    // compiler's business rather than something to rely on: initialising these eagerly read
    // "All" before it had been assigned and threw a TypeInitializationException on the first
    // venue write. Deferring to first use puts them after the static constructor has finished,
    // whichever half of the class it ran first.
    private static readonly Lazy<Dictionary<string, Province>> SlugIndex =
        new(() => All.ToDictionary(province => province.Slug));

    private static readonly Lazy<IReadOnlyList<string>> NameList =
        new(() => [.. All.Select(province => province.Name)]);

    /// <summary>The canonical names, in plate-code order.</summary>
    public static IReadOnlyList<string> Names => NameList.Value;

    /// <summary>
    /// The slug for anything somebody typed. Trims, folds the Turkish letters by the table
    /// above, drops what is left that is not a letter, and lower-cases the rest with the
    /// invariant culture - which is safe once the dotted and dotless I are already gone.
    /// </summary>
    public static string ToSlug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);

        foreach (var character in value.Trim())
        {
            if (SlugMap.TryGetValue(character, out var mapped))
            {
                builder.Append(mapped);
            }
            else if (char.IsLetter(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }

    /// <summary>Whether this is one of the 81, however it was capitalised or spelled.</summary>
    public static bool IsProvince(string? value) => SlugIndex.Value.ContainsKey(ToSlug(value));

    /// <summary>
    /// The canonical name for anything that names one of the 81, or null.
    ///
    /// This is what turns "ISTANBUL", "istanbul" and "Istanbul" into the single value that
    /// reaches the column, so two venues in the same city never sort or group apart.
    /// </summary>
    public static string? CanonicalName(string? value) =>
        SlugIndex.Value.TryGetValue(ToSlug(value), out var province) ? province.Name : null;
}
