using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.PublishEvent;

/// <summary>
/// Takes an event out of Draft and makes it public. This is the moment it claims its venue,
/// so it is the moment every condition about the venue is decided.
/// </summary>
public sealed record PublishEventCommand(Guid Id) : IRequest<EventDetailDto>;
