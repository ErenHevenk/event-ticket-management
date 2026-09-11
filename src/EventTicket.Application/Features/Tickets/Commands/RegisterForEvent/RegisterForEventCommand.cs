using EventTicket.Application.Common.Idempotency;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

/// <summary>
/// A participant claims one seat per entry in <paramref name="Attendees"/>, for themselves
/// and optionally for friends - registering several is all-or-none, inside one row lock
/// (ADR-0306). The participant account is always taken from the bearer token, never from the
/// body, so nobody registers *as* somebody else; who each ticket is actually *for* is what
/// <see cref="AttendeeDetails"/> carries, and a friend's ticket is never attributed to the
/// caller's own name.
///
/// An empty or absent list is not an error - it means exactly one ticket, unattributed,
/// preserving what registration did before this existed rather than forcing every existing
/// caller to start sending attendee data it does not have yet.
/// </summary>
/// <param name="IdempotencyKey">The caller's own <c>Idempotency-Key</c> header value, if sent.
/// Optional - absent or blank, this command behaves exactly as it did before ADR-0313, and a
/// resubmission genuinely claims a second seat. See <c>IdempotencyBehavior</c>.</param>
public sealed record RegisterForEventCommand(
    Guid EventId, IReadOnlyList<AttendeeDetails> Attendees, string? IdempotencyKey = null)
    : IRequest<IReadOnlyList<TicketDetailsDto>>, IIdempotentRequest;
