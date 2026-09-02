using EventTicket.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicket.Infrastructure.Persistence;

/// <summary>
/// ADR-0201's claim, guaranteed rather than merely decided: opens a transaction and takes a
/// row lock on the venue with <c>SELECT ... FOR UPDATE</c>. A second publish into the same
/// room blocks on that statement until the first transaction commits or rolls back, so the
/// schedule the handler reads afterwards cannot be invalidated by a request it never saw.
///
/// The venue row is the lock, not the events: two publishes into one room are two different
/// event rows, and the venue is the only row they both touch. See ADR-0203.
/// </summary>
public sealed class PostgresVenueScheduleLock(ApplicationDbContext context) : IVenueScheduleLock
{
    public async Task<IVenueScheduleLockScope> AcquireAsync(
        Guid venueId,
        CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM venues WHERE id = {venueId} FOR UPDATE",
            cancellationToken);

        return new Scope(transaction);
    }

    private sealed class Scope(IDbContextTransaction transaction) : IVenueScheduleLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
