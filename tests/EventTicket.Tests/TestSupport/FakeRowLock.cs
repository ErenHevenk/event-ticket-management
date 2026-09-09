using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// A lock that locks nothing, and counts what it was asked to do.
///
/// The in-memory provider has no row to lock and no transaction to hold one in, so the
/// handler tests exercise the decision on its own; the lock itself is verified by racing it
/// against real PostgreSQL - see docs/TESTING.md.
///
/// What the counters allow a test to say is that the handler asked for the lock at all, and
/// committed it - and, more usefully, that a *refused* handler holds the lock and never
/// commits, since not committing is what rolls the transaction back. Both would silently
/// stop being true if somebody refactored the transaction away.
/// </summary>
public sealed class FakeRowLock : IRowLock
{
    public List<Guid> LockedEvents { get; } = [];

    /// <summary>Each <see cref="OnEventsAsync"/> call, exactly as it locked them - id order,
    /// so a test can assert the caller's own event order never leaked into the lock order.</summary>
    public List<IReadOnlyList<Guid>> LockedEventBatches { get; } = [];

    public List<Guid> LockedVenues { get; } = [];

    public List<Guid> LockedRefreshTokens { get; } = [];

    public List<Guid> LockedPasswordResetTokens { get; } = [];

    public int Commits { get; private set; }

    public Task<IRowLockScope> OnEventAsync(Guid eventId, CancellationToken cancellationToken)
    {
        LockedEvents.Add(eventId);

        return Task.FromResult<IRowLockScope>(new Scope(this));
    }

    public Task<IRowLockScope> OnEventsAsync(IReadOnlyList<Guid> eventIds, CancellationToken cancellationToken)
    {
        var ordered = eventIds.OrderBy(id => id).ToList();
        LockedEvents.AddRange(ordered);
        LockedEventBatches.Add(ordered);

        return Task.FromResult<IRowLockScope>(new Scope(this));
    }

    public Task<IRowLockScope> OnVenueAsync(Guid venueId, CancellationToken cancellationToken)
    {
        LockedVenues.Add(venueId);

        return Task.FromResult<IRowLockScope>(new Scope(this));
    }

    public Task<IRowLockScope> OnRefreshTokenAsync(Guid refreshTokenId, CancellationToken cancellationToken)
    {
        LockedRefreshTokens.Add(refreshTokenId);

        return Task.FromResult<IRowLockScope>(new Scope(this));
    }

    public Task<IRowLockScope> OnPasswordResetTokenAsync(
        Guid passwordResetTokenId, CancellationToken cancellationToken)
    {
        LockedPasswordResetTokens.Add(passwordResetTokenId);

        return Task.FromResult<IRowLockScope>(new Scope(this));
    }

    private sealed class Scope(FakeRowLock owner) : IRowLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            owner.Commits++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
