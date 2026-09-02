using EventTicket.Application.Features.Auth.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Auth.Queries.GetCurrentUser;

/// <summary>No parameters: always resolves to whoever the access token belongs to.</summary>
public sealed record GetCurrentUserQuery : IRequest<CurrentUserDto>;
