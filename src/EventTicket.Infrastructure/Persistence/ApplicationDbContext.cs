using System.Reflection;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<EventRequiredField> EventRequiredFields => Set<EventRequiredField>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Favourite> Favourites => Set<Favourite>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Every IEntityTypeConfiguration in this assembly, so adding a new entity means
        // adding one configuration file rather than editing this method.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }

    // The table name is written out rather than interpolated, for the same reason
    // PostgresRowLock's own raw SQL does - a table name cannot be a parameter, and building
    // one from a string is how an injection gets in. Only the id is a parameter.
    //
    // virtual so EventTicket.Tests' TestApplicationDbContext can give the in-memory provider a
    // working substitute - ExecuteSqlInterpolatedAsync is relational-only and throws against
    // it. The real, raw-SQL path this override stands in for is proven live instead, the same
    // way PostgresRowLock's own SELECT ... FOR UPDATE is - see docs/TESTING.md.
    public virtual Task DeleteIdempotencyKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
        Database.ExecuteSqlInterpolatedAsync($"DELETE FROM idempotency_keys WHERE id = {id}", cancellationToken);
}
