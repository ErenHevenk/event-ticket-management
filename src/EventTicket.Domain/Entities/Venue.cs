using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class Venue : BaseEntity
{
    public required string Name { get; set; }

    public required string Address { get; set; }

    /// <summary>The city customers filter and browse by. Free text, not a lookup table.</summary>
    public required string City { get; set; }

    /// <summary>Physical seat count. An event may never be published above it.</summary>
    public int Capacity { get; set; }

    public ICollection<Event> Events { get; set; } = [];
}
