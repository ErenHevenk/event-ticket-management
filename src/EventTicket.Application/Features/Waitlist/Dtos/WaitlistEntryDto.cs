namespace EventTicket.Application.Features.Waitlist.Dtos;

/// <summary>
/// One row of "my waitlist". <see cref="Position"/> is 1 for the next person promoted, 2 for
/// the one after - a live read, not a stored value, so it always reflects who is still ahead.
/// </summary>
public sealed record WaitlistEntryDto(
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    int Position,
    DateTimeOffset CreatedDate);
