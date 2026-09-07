namespace EventTicket.Domain.Rules;

/// <summary>
/// Categories are a short, shared vocabulary. The only rule worth stating is that the
/// vocabulary has no near-duplicates in it.
/// </summary>
public static class CategoryRules
{
    public const int MaxNameLength = 100;

    /// <summary>
    /// Slugs are ours and short by construction - the longest in the shipped vocabulary is
    /// "nature-walk". Bounded so the column is not a second name field.
    /// </summary>
    public const int MaxSlugLength = 50;

    /// <summary>
    /// The stored form of a name: surrounding space removed. Casing is left as the author
    /// typed it, because "Software" is how it should read on a badge.
    /// </summary>
    public static string Normalize(string name) => name.Trim();

    /// <summary>
    /// Whether two names would be the same entry in the vocabulary. Comparing without case
    /// stops "Software" and "software" becoming two categories that mean one thing.
    /// </summary>
    public static bool NameEquals(string left, string right) =>
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
}
