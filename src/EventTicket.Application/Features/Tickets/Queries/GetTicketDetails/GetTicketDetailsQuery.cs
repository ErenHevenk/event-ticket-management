using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;

/// <summary>One ticket with its QR image. Readable only by the participant who holds it.</summary>
public sealed record GetTicketDetailsQuery(Guid TicketId) : IRequest<TicketDetailsDto>;
