namespace EventTicket.Domain.Rules;

/// <summary>
/// The categories this product ships, in the order the discovery panel offers them.
///
/// Replaced the founding four (Software, Music, Business, Sports) in ADR-0020 §8. Each carries
/// a slug because a name cannot be relied on - see ADR-0208 - and the English name here is the
/// fallback for anywhere that has no label for the slug rather than the label itself.
/// </summary>
public static class CategoryVocabulary
{
    public static readonly IReadOnlyList<(string Slug, string Name)> All =
    [
        ("stand-up", "Stand-up"),
        ("festival", "Festival"),
        ("concert", "Concert"),
        ("nature-walk", "Nature walk"),
        ("theatre", "Theatre"),
        ("workshop", "Workshop"),
        ("sports", "Sports"),
        ("exhibition", "Exhibition"),
        ("cinema", "Cinema"),
        ("conference", "Conference")
    ];

    public static IEnumerable<string> Slugs => All.Select(entry => entry.Slug);
}
