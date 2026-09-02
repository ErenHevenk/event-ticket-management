using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResultDto>;
