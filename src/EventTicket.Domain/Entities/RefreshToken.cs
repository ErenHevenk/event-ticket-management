using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }

    public required string Token { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the token is rotated or the session is signed out.</summary>
    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public User? User { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
