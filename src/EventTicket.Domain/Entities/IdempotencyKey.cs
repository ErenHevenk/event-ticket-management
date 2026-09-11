using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One claim on an <c>Idempotency-Key</c> header value, scoped to the caller and the request
/// type it was sent with - the same key sent by two different users, or reused for a different
/// kind of request, claims a different row. See ADR-0313.
/// </summary>
public class IdempotencyKey : BaseEntity
{
    public Guid UserId { get; set; }

    /// <summary>The MediatR request's own type name - <c>"CheckoutCommand"</c>, not an endpoint
    /// route - so the same key value sent to two different commands never collides.</summary>
    public required string RequestName { get; set; }

    /// <summary>The header value itself, verbatim.</summary>
    public required string Key { get; set; }

    /// <summary>A hash of the request body this key was first claimed with. A replay of the
    /// exact same request matches it; the same key reused for a different body does not, and is
    /// refused rather than silently answering for the wrong request.</summary>
    public required string RequestHash { get; set; }

    /// <summary>Null while the original request is still being handled. A second request
    /// arriving with the same key while this is still null is a concurrent duplicate, not a
    /// retry of a finished one.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>
    /// A JSON array of the ticket ids the first attempt issued, null until
    /// <see cref="CompletedAt"/> is set. A replay rebuilds the response by reading these
    /// tickets back live, through the same query <c>GET /api/tickets/{id}</c> uses, rather than
    /// this row holding a second copy of attendee details and a QR image nothing ever expires -
    /// ADR-0019 §5's "hold less of it" applied here, and it means a replay reflects a ticket
    /// cancelled since the first attempt rather than repeating a stale "Active".
    /// </summary>
    public string? TicketIds { get; set; }

    public DateTimeOffset CreatedDate { get; set; }
}
