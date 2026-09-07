using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class PasswordResetToken : BaseEntity
{
    public Guid UserId { get; set; }

    public required string Token { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set once the token resets a password. A used token is spent, not reusable.</summary>
    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public User? User { get; set; }

    public bool IsActive(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;
}
