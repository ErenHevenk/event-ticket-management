using EventTicket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// <c>ApplicationDbContext.DeleteIdempotencyKeyAsync</c> uses raw SQL
/// (<c>ExecuteSqlInterpolatedAsync</c>), which the in-memory provider these tests run against
/// does not support. This override reaches the same outcome - the row is gone - through the
/// tracked <c>DbSet</c> instead, so <c>IdempotencyBehavior</c>'s own decision to call it can
/// still be checked without a real Postgres connection. The raw-SQL path itself is a
/// relational-only mechanism the same way <c>PostgresRowLock</c>'s locking is, and is proven
/// live - see docs/TESTING.md and tools/race-checkout-idempotency.py.
/// </summary>
public sealed class TestApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : ApplicationDbContext(options)
{
    public override async Task DeleteIdempotencyKeyAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        var row = await IdempotencyKeys.FindAsync([id], cancellationToken);
        if (row is not null)
        {
            IdempotencyKeys.Remove(row);
            await SaveChangesAsync(cancellationToken);
        }
    }
}
