using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class Category : BaseEntity
{
    /// <summary>
    /// What the category is called on screen when it has no <see cref="Slug"/>, and the
    /// fallback when it has one we have no label for.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// A stable machine key for the categories this product ships, and <c>null</c> for any an
    /// Admin adds later. See ADR-0208.
    ///
    /// It is not a translation mechanism - it is the thing that says <b>this row is one of
    /// ours</b>. Two kinds of row live in this table: a fixed vocabulary that is interface text
    /// by every test except where it happens to be stored, and categories somebody typed in
    /// whatever language they chose. Nothing else in the schema tells them apart, so without
    /// this the system has to treat all categories as one kind or the other, and either answer
    /// is wrong for half of them.
    ///
    /// Screens resolve <c>category.{slug}</c> and fall back to <see cref="Name"/>. Renaming a
    /// seeded category therefore changes nothing: the slug is what the label, the discovery
    /// panel's icon and the ticket's scene are keyed on, not the name they used to match on.
    /// </summary>
    public string? Slug { get; set; }

    public ICollection<Event> Events { get; set; } = [];
}
