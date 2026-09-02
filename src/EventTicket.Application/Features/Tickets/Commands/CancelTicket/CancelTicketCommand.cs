using MediatR;

namespace EventTicket.Application.Features.Tickets.Commands.CancelTicket;

/// <summary>Gives a ticket back. The seat becomes available again immediately.</summary>
public sealed record CancelTicketCommand(Guid TicketId) : IRequest;
