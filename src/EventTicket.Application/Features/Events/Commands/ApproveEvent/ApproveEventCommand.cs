using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.ApproveEvent;

/// <summary>
/// An Admin lets a submitted event through. That is the only way an event becomes
/// <c>Published</c> (ADR-0016). The room was claimed when it was submitted, so this does
/// not take a venue lock and does not re-check occupancy - doing either would refuse an
/// Admin for a clash they can neither see nor fix (ADR-0206).
/// </summary>
public sealed record ApproveEventCommand(Guid Id) : IRequest<EventDetailDto>;
