using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

/// <summary>
/// A participant claims a seat at a published event. The participant is taken from the
/// bearer token, never from the request body, so nobody can register on somebody else's
/// behalf.
/// </summary>
public sealed record RegisterForEventCommand(Guid EventId) : IRequest<TicketDetailsDto>;
