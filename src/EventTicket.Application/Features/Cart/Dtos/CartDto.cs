namespace EventTicket.Application.Features.Cart.Dtos;

/// <summary>
/// One line of the caller's cart.
///
/// <para>
/// <b>No price yet.</b> <c>Event.Price</c> does not exist until #107 lands, so a line reports
/// what it intends to buy and not what it will cost. When the field arrives this record gains
/// the unit price and the line total, and both are computed on the server from the event's
/// current price - <b>never from anything the client sends</b>, which is how a cart becomes a
/// place to buy a ticket for a price you chose yourself.
/// </para>
/// </summary>
public sealed record CartLineDto(
    Guid EventId,
    string EventTitle,
    string CategoryName,
    string VenueName,
    string VenueCity,
    DateTimeOffset EventStartDate,
    DateTimeOffset EventEndDate,
    string EventStatus,
    int Quantity,
    DateTimeOffset UpdatedDate);

/// <summary>
/// The caller's whole cart.
///
/// <para>
/// <c>TotalQuantity</c> is the number of tickets, not the number of lines - three lines of two
/// is six tickets, and six is the number a participant recognises as "what is in my cart".
/// </para>
/// </summary>
public sealed record CartDto(
    IReadOnlyCollection<CartLineDto> Lines,
    int TotalQuantity);
