using EventTicket.Application.Common.Idempotency;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Commands.Checkout;

/// <summary>
/// One event's worth of a checkout: which event, and the attendee details for every ticket
/// this line buys. Unlike <c>RegisterForEventCommand</c>, an empty <see cref="Attendees"/> is
/// not "one unattributed ticket" - checkout has no caller old enough to need that fallback, so
/// an empty line is simply an empty order for that event and the validator rejects it.
///
/// <para>
/// <see cref="SelfIndex"/> says which of <see cref="Attendees"/> is the caller themselves, when
/// one is (#155). That entry, and only that one, has the deferred fields its event asks for
/// taken from the caller's profile where it left them empty - see <c>SelfAttendee</c>. An index
/// rather than a flag on each attendee, so "at most one per line" is the shape of the request
/// rather than a rule somebody has to remember to check.
/// </para>
/// </summary>
public sealed record CheckoutLine(
    Guid EventId, IReadOnlyList<AttendeeDetails> Attendees, int? SelfIndex = null);

/// <summary>
/// Buys every line at once, all or none, under one lock spanning every event in the order
/// (ADR-0020 §5, #108). The participant account is always taken from the bearer token, the
/// same as registration - nobody checks out *as* somebody else.
///
/// <para>
/// The cart (#145) is where a line's quantity came from, but it is not read here - nothing
/// about a cart holds a seat or an attendee's details (ADR-0020 §4), so the checkout screen
/// already turned each line's quantity into that many attendee forms before this command ever
/// sees the order. What this command does own: it removes the caller's cart lines for the
/// events this checkout just turned into tickets, in the same transaction, so the cart can
/// never be read back showing a line that already became a ticket.
/// </para>
/// </summary>
/// <param name="IdempotencyKey">The caller's own <c>Idempotency-Key</c> header value, if sent.
/// Optional - absent or blank, this command behaves exactly as it did before ADR-0313, and a
/// resubmission genuinely buys a second time. See <c>IdempotencyBehavior</c>.</param>
/// <param name="CaptchaToken">A solved CAPTCHA challenge, when the caller was asked for one -
/// null on every request today, since nothing yet asks (ADR-0311, <c>NoopCaptchaVerifier</c> is
/// the only <c>ICaptchaVerifier</c> registered). The field exists so wiring a real provider in
/// later is a config change and one caller, not a new field threaded through every layer at
/// that point.</param>
public sealed record CheckoutCommand(
    IReadOnlyList<CheckoutLine> Lines, string? IdempotencyKey = null, string? CaptchaToken = null)
    : IRequest<IReadOnlyList<TicketDetailsDto>>, IIdempotentRequest;
