using EventTicket.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicket.Infrastructure.Persistence;

/// <summary>
/// Rule 4, guaranteed rather than merely decided: opens a transaction and takes a row lock
/// on the event with <c>SELECT ... FOR UPDATE</c>. A second registration for the same event
/// blocks on that statement until the first transaction commits or rolls back, so the ticket
/// count the handler reads afterward is never invalidated by a request it never saw.
///
/// See ADR-0300 for why this is a row lock rather than an optimistic counter on Event.
/// </summary>
public sealed class PostgresEventCapacityLock(ApplicationDbContext context) : IEventCapacityLock
{
    public async Task<IEventCapacityLockScope> AcquireAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM events WHERE id = {eventId} FOR UPDATE",
                cancellationToken);
        }
        catch
        {
            // The FOR UPDATE statement itself can throw - a cancelled request, a dropped
            // connection - and nothing else would ever dispose the transaction it opened.
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    private sealed class Scope(IDbContextTransaction transaction) : IEventCapacityLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
