using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Security;
using EventTicket.Domain.Enums;

namespace EventTicket.API.Common;

/// <summary>
/// Reads the caller's identity from the validated token on the current request.
///
/// Handlers ask this rather than trusting a user id in a request body, which is what stops
/// a participant from leaving feedback under somebody else's name by editing the payload.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User
                .FindFirst(JwtClaimNames.Subject)?.Value;

            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public UserRole? Role
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User
                .FindFirst(JwtClaimNames.Role)?.Value;

            return Enum.TryParse<UserRole>(value, ignoreCase: true, out var role) ? role : null;
        }
    }

    public bool IsApproved =>
        httpContextAccessor.HttpContext?.User.FindFirst(JwtClaimNames.IsApproved)?.Value != "false";

    public bool IsAuthenticated =>
        httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public Guid RequireUserId() =>
        UserId ?? throw new UnauthorizedAccessException(
            "This operation needs a signed-in user, but the request carried no valid token.");
}
