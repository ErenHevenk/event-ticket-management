using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The persistence surface handlers are allowed to see. Infrastructure's DbContext
/// implements it, which keeps Application free of a provider dependency and lets tests
/// swap in a different provider without a mocking framework.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Event> Events { get; }
    DbSet<Venue> Venues { get; }
    DbSet<Category> Categories { get; }
    DbSet<City> Cities { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<EventRequiredField> EventRequiredFields { get; }
    DbSet<WaitlistEntry> WaitlistEntries { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Favourite> Favourites { get; }
    DbSet<CheckIn> CheckIns { get; }
    DbSet<Feedback> Feedbacks { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<IdempotencyKey> IdempotencyKeys { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Frees a claimed idempotency key without going through the change tracker - used only
    /// from <c>IdempotencyBehavior</c>'s failure path, where the tracked context may already
    /// hold other entities staged by the request that just threw, and a second
    /// <see cref="SaveChangesAsync"/> through the tracker would try to flush those too. See
    /// ADR-0313.
    /// </summary>
    Task DeleteIdempotencyKeyAsync(Guid id, CancellationToken cancellationToken = default);
}
