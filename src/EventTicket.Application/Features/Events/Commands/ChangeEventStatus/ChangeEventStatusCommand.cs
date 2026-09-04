using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.ChangeEventStatus;

/// <summary>
/// The rest of the lifecycle: closing registration by hand, marking an event as happened,
/// and calling one off.
///
/// Approving and rejecting are not routed through here either. Those are Admin-only, they
/// write <c>EventApproved</c> / <c>EventRejected</c> rather than a name derived from the
/// target status, and folding them in would put an organizer through Rule 11 onto a
/// decision that is not theirs (ADR-0016).
/// </summary>
public sealed record ChangeEventStatusCommand(Guid Id, EventStatus TargetStatus)
    : IRequest<EventDetailDto>;
