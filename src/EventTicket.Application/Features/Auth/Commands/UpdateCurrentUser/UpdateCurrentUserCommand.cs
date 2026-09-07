using EventTicket.Application.Features.Auth.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;

/// <param name="NationalIdNumber">
/// Null or blank leaves the stored value unchanged - GET never returns it in full (see
/// <see cref="CurrentUserDto.NationalIdNumberMasked"/>), so there is nothing for a client to
/// round-trip back unedited the way there is for every other field here.
/// </param>
public sealed record UpdateCurrentUserCommand(
    string Name,
    string Email,
    DateOnly? DateOfBirth,
    Gender? Gender,
    Nationality? Nationality,
    string? NationalIdNumber) : IRequest<CurrentUserDto>;
