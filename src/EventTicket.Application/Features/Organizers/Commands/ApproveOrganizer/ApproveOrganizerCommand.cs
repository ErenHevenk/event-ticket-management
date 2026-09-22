using EventTicket.Application.Features.Organizers.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Organizers.Commands.ApproveOrganizer;

public sealed record ApproveOrganizerCommand(Guid Id) : IRequest<OrganizerListItemDto>;
