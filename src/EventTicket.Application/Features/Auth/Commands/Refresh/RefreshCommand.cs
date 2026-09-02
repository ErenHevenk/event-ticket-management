using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.Refresh;

public sealed record RefreshCommand(string RefreshToken) : IRequest<AuthResultDto>;
