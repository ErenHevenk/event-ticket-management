using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Auth.Dtos;

public sealed record CurrentUserDto(Guid Id, string Name, string Email, UserRole Role, DateTimeOffset CreatedDate);
