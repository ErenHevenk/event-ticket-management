using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.RegisterOrganizer;

public sealed record RegisterOrganizerCommand(
    string Name,
    string OrganizationName,
    string Email,
    string Phone,
    string Password) : IRequest<AuthResultDto>;
