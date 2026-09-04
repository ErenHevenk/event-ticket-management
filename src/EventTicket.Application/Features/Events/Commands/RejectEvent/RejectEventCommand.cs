using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.RejectEvent;

/// <summary>
/// An Admin sends a submitted event back. It returns to <c>Draft</c> carrying the reason,
/// so the organizer can fix it and resubmit; a rejection with no reason is a dead end for
/// whoever has to act on it (ADR-0016).
///
/// Landing in Draft also gives the room back, the same way cancelling does.
/// </summary>
public sealed record RejectEventCommand(Guid Id, string Reason) : IRequest<EventDetailDto>;
