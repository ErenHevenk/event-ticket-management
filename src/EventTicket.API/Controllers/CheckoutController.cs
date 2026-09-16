using EventTicket.API.Common;
using EventTicket.Application.Features.Tickets.Commands.Checkout;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EventTicket.API.Controllers;

/// <summary>
/// Buys every line of an order at once (#108, ADR-0020 §5). The card form itself never
/// reaches here - ADR-0020 §6 keeps the number in the browser, so this endpoint only ever
/// sees the order it is asked to complete, never a card number, an expiry or a CVV.
/// </summary>
[Authorize(Roles = Roles.Participant)]
[Route("api/checkout")]
public sealed class CheckoutController : ApiControllerBase
{
    /// <summary>
    /// Every ticket in the order, all issued or none. A 409 names the first line that failed
    /// (<c>eventId</c> in the <c>ProblemDetails</c> extensions, the same shape a single
    /// registration's 409 already carries) - see <c>RegistrationConflicts</c>.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimiterPolicies.Checkout)]
    [ProducesResponseType(typeof(IReadOnlyList<TicketDetailsDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<IReadOnlyList<TicketDetailsDto>>> Checkout(
        [FromBody] CheckoutRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var lines = request.Lines
            .Select(line => new CheckoutLine(
                line.EventId,
                line.Attendees
                    .Select(attendee => new AttendeeDetails(
                        attendee.FirstName,
                        attendee.Surname,
                        attendee.DateOfBirth,
                        attendee.Gender,
                        attendee.Nationality,
                        attendee.IdNumber))
                    .ToList(),
                line.SelfIndex))
            .ToList();

        var tickets = await Sender.Send(
            new CheckoutCommand(lines, idempotencyKey, request.CaptchaToken), cancellationToken);

        // A plain URI rather than CreatedAtAction: this endpoint lives on a different
        // controller than GetById, and the location it points to - one ticket out of a
        // possibly multi-event order - is already an approximation (Register makes the same
        // choice for a multi-attendee party). The route itself is stable and owned by
        // TicketsController either way.
        return Created($"/api/tickets/{tickets[0].Id}", tickets);
    }

    /// <summary>The order: one line per event, one <see cref="AttendeeDetailsRequest"/> per
    /// ticket that line buys. <see cref="CaptchaToken"/> is never populated by this app's own
    /// frontend today - nothing yet asks for one (ADR-0311) - carried on the wire only so a
    /// future challenge has somewhere to arrive without a contract change.</summary>
    public sealed record CheckoutRequest(
        IReadOnlyList<CheckoutLineRequest> Lines, string? CaptchaToken = null);

    /// <summary>One event's worth of the order. <see cref="SelfIndex"/> marks which attendee is
    /// the caller themselves, when one is - see <c>CheckoutLine.SelfIndex</c> (#155).</summary>
    public sealed record CheckoutLineRequest(
        Guid EventId, IReadOnlyList<AttendeeDetailsRequest> Attendees, int? SelfIndex = null);

    /// <summary>One ticket's worth of attendee details - the same shape registration's own
    /// request body already uses (<c>TicketsController.AttendeeDetailsRequest</c>), repeated
    /// here rather than shared: the two are free to diverge (checkout has no equivalent of
    /// registration's "empty means one unattributed ticket"), and a field either endpoint adds
    /// for its own reason should not silently appear on the other's contract.</summary>
    public sealed record AttendeeDetailsRequest(
        string? FirstName,
        string? Surname,
        DateOnly? DateOfBirth,
        Gender? Gender,
        Nationality? Nationality,
        string? IdNumber);
}
