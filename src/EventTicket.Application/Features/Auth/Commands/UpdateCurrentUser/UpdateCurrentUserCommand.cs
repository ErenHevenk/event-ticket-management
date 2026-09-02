using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;

public sealed record UpdateCurrentUserCommand(string Name, string Email) : IRequest<CurrentUserDto>;
