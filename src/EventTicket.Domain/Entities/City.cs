namespace EventTicket.Domain.Entities;

/// <summary>
/// One of the 81 provinces of Türkiye, as the Ministry of the Interior lists them.
///
/// Reference data the product ships, not anything a user creates - there is no screen that
/// adds one, and the seed is the whole table (ADR-0210).
///
/// The second entity in the model without a surrogate key, and for the same reason
/// <see cref="EventRequiredField"/> has none: the name <b>is</b> the identity. It is stable,
/// unique, and already the value every consumer of a venue holds, so a <c>Guid Id</c> would
/// buy nothing and would put a join into five projections that read <c>venue.City</c> today -
/// two of them in another module.
/// </summary>
public class City
{
    /// <summary>The display form, and the value stored in <c>venues.city</c>.</summary>
    public required string Name { get; set; }

    /// <summary>The official 1-81 numbering. The order the list is offered in.</summary>
    public int PlateCode { get; set; }

    /// <summary>Lower-case ASCII, for matching what somebody typed. Never produced by ToLower.</summary>
    public required string Slug { get; set; }

    public ICollection<Venue> Venues { get; set; } = [];
}
