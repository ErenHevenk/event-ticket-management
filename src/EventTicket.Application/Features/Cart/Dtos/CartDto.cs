namespace EventTicket.Application.Features.Cart.Dtos;

/// <summary>
/// One line of the caller's cart.
///
/// <para>
/// <b>The money is computed on the server, never sent by the client.</b> <see cref="UnitPrice"/>
/// is read from the event and <see cref="LineTotal"/> is that times <see cref="Quantity"/>. A
/// cart that accepted a price from the browser would be a place to buy a ticket for a price you
/// chose yourself.
/// </para>
///
/// <para>
/// <b>A line does not hold a price any more than it holds a seat</b> (ADR-0020 §4). The figure
/// here is the event's price <i>now</i>, re-read on every call, so an organizer raising a price
/// changes what a line already sitting in a cart says it will cost. The price is fixed at
/// checkout and snapshotted onto the ticket as <c>PricePaid</c> - that is the number that is
/// promised, and this one is a quote. Snapshotting it here instead would let a cart hold
/// yesterday's price open indefinitely, which is a discount nobody granted.
/// </para>
/// </summary>
public sealed record CartLineDto(
    Guid EventId,
    string EventTitle,
    string CategoryName,

    /// <summary>
    /// The category's machine key, or null for one an Admin added (ADR-0208).
    ///
    /// On the wire because a cart line shows the category, and a shipped category reads in the
    /// chosen language. Without it the line printed the stored name, so the same event read
    /// "Sinema" on the tile that led to it and "Cinema" once it was in the basket (#169).
    /// </summary>
    string? CategorySlug,
    string VenueName,
    string VenueCity,
    DateTimeOffset EventStartDate,
    DateTimeOffset EventEndDate,
    string EventStatus,
    int Quantity,

    /// <summary>What one ticket for this event costs right now. Zero means free (ADR-0020 §3).</summary>
    decimal UnitPrice,

    /// <summary><see cref="UnitPrice"/> times <see cref="Quantity"/>.</summary>
    decimal LineTotal,

    DateTimeOffset UpdatedDate);

/// <summary>
/// The caller's whole cart.
///
/// <para>
/// <c>TotalQuantity</c> is the number of tickets, not the number of lines - three lines of two
/// is six tickets, and six is the number a participant recognises as "what is in my cart".
/// </para>
///
/// <para>
/// <c>TotalPrice</c> is the sum of the line totals, added up on the server for the same reason
/// each line is: a client that adds the lines up itself will disagree with the server the first
/// time a price changes between two calls, and the one it shows is the one the participant will
/// argue with.
/// </para>
/// </summary>
public sealed record CartDto(
    IReadOnlyCollection<CartLineDto> Lines,
    int TotalQuantity,
    decimal TotalPrice);
