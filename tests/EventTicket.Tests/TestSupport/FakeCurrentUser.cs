using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Enums;

namespace EventTicket.Tests.TestSupport;

/// <summary>Stands in for the identity a validated token would have supplied.</summary>
public sealed class FakeCurrentUser(Guid? userId, UserRole? role) : ICurrentUser
{
    public Guid? UserId { get; } = userId;

    public UserRole? Role { get; } = role;

    public bool IsAuthenticated => UserId.HasValue;

    public Guid RequireUserId() =>
        UserId ?? throw new UnauthorizedAccessException("No signed-in user.");
}
