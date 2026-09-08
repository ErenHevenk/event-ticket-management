using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class Venue : BaseEntity
{
    public required string Name { get; set; }

    public required string Address { get; set; }

    /// <summary>
    /// The city customers filter and browse by: one of the 81 provinces, stored by its
    /// canonical name and backed by a foreign key to <see cref="Entities.City"/> (ADR-0210).
    /// It was free text until then, which is why the demo database grew Istanbul, ankara
    /// and advad side by side.
    /// </summary>
    public required string City { get; set; }

    public City? CityRef { get; set; }

    /// <summary>Physical seat count. An event may never be published above it.</summary>
    public int Capacity { get; set; }

    public ICollection<Event> Events { get; set; } = [];
}
