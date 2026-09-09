using EventTicket.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicket.Infrastructure.Persistence;

/// <summary>
/// Opens a transaction and takes <c>SELECT ... FOR UPDATE</c> on one row. A second writer
/// asking for the same row blocks on that statement until the first transaction commits or
/// rolls back.
///
/// The table name is written out per method rather than interpolated, because a table name
/// cannot be a parameter and building one from a string is how an injection gets in. Only
/// the id is a parameter, and it is a Guid.
/// </summary>
public sealed class PostgresRowLock(ApplicationDbContext context) : IRowLock
{
    public async Task<IRowLockScope> OnEventAsync(Guid eventId, CancellationToken cancellationToken)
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
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    public async Task<IRowLockScope> OnEventsAsync(IReadOnlyList<Guid> eventIds, CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // ORDER BY id ... FOR UPDATE locks the matched rows in id order, so two overlapping
            // batches always contend for the same first row rather than each holding what the
            // other is waiting for - see IRowLock.OnEventsAsync's own comment.
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM events WHERE id = ANY({eventIds.ToArray()}) ORDER BY id FOR UPDATE",
                cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    public async Task<IRowLockScope> OnVenueAsync(Guid venueId, CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM venues WHERE id = {venueId} FOR UPDATE",
                cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    public async Task<IRowLockScope> OnRefreshTokenAsync(Guid refreshTokenId, CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM refresh_tokens WHERE id = {refreshTokenId} FOR UPDATE",
                cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    public async Task<IRowLockScope> OnPasswordResetTokenAsync(
        Guid passwordResetTokenId, CancellationToken cancellationToken)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM password_reset_tokens WHERE id = {passwordResetTokenId} FOR UPDATE",
                cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new Scope(transaction);
    }

    private sealed class Scope(IDbContextTransaction transaction) : IRowLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
