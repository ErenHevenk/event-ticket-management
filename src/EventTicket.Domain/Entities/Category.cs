using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class Category : BaseEntity
{
    public required string Name { get; set; }

    public ICollection<Event> Events { get; set; } = [];
}
