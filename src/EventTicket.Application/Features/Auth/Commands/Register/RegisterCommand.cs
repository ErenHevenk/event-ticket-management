using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.Register;

public sealed record RegisterCommand(string Name, string Email, string Password) : IRequest<AuthResultDto>;
