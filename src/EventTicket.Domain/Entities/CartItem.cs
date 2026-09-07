using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One line of a participant's cart: an event, and how many tickets they intend to buy for it.
///
/// <para>
/// <b>A cart line holds no seat.</b> Nothing here is reserved, counted against capacity, or
/// promised. The seat is claimed at checkout, inside the event row lock that already guards
/// registration - see ADR-0020 §4. A line can therefore be sitting in a cart for an event that
/// filled up an hour ago, and checkout is where that is discovered and reported per line.
/// </para>
///
/// <para>
/// One row per participant per event: adding an event that is already in the cart changes the
/// quantity rather than adding a second line.
/// </para>
/// </summary>
public class CartItem : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid EventId { get; set; }

    /// <summary>How many tickets this line intends to buy. See <c>CartRules</c> for the bounds.</summary>
    public int Quantity { get; set; }

    /// <summary>
    /// When the line last changed, not when it was first created - a cart is ordered by what
    /// the participant touched most recently, and changing a quantity is touching it.
    /// </summary>
    public DateTimeOffset UpdatedDate { get; set; }

    public User? User { get; set; }
    public Event? Event { get; set; }
}
