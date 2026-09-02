using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Queries.GetUserTickets;

/// <summary>Every ticket the caller holds, newest first. Active, cancelled and used alike.</summary>
public sealed record GetUserTicketsQuery : IRequest<IReadOnlyCollection<TicketListItemDto>>;
