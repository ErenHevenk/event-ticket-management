using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.ChangeEventStatus;

/// <summary>
/// The rest of the lifecycle: closing registration by hand, marking an event as happened,
/// and calling one off.
///
/// Publishing is deliberately not routed through here. It is the only transition with
/// conditions of its own - the venue must fit and must be free - and folding it in would
/// mean a handler that behaves completely differently depending on one argument.
/// </summary>
public sealed record ChangeEventStatusCommand(Guid Id, EventStatus TargetStatus)
    : IRequest<EventDetailDto>;
