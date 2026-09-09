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

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
