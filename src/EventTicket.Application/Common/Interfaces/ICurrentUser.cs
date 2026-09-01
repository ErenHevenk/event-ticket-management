using EventTicket.Domain.Enums;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Who is making the current request, read from the validated JWT. Handlers never take a
/// user id from the request body - that would let a caller act as somebody else.
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    UserRole? Role { get; }

    bool IsAuthenticated { get; }

    /// <summary>Throws when called outside an authenticated request; use inside [Authorize] handlers.</summary>
    Guid RequireUserId();
}
