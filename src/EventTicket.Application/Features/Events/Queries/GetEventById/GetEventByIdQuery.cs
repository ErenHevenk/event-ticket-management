using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetEventById;

/// <summary>
/// One event in full. A draft is answered only to its own organizer and to an admin;
/// to anybody else it is a 404 rather than a 403, because a 403 would confirm that a draft
/// with that id exists.
/// </summary>
public sealed record GetEventByIdQuery(Guid Id) : IRequest<EventDetailDto>;
