using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// A lock that locks nothing, and counts what it was asked to do.
///
/// The in-memory provider has no row to lock and no transaction to hold one in, so the
/// handler tests exercise the decision on its own; the row lock itself is verified by hand
/// against real PostgreSQL, see docs/TESTING.md. What these counters allow a test to say is
/// that the handler asked for the lock at all, and committed it - which is the part that
/// would silently stop happening if somebody refactored the transaction away.
/// </summary>
public sealed class FakeVenueScheduleLock : IVenueScheduleLock
{
    public List<Guid> Acquired { get; } = [];

    public int Commits { get; private set; }

    public Task<IVenueScheduleLockScope> AcquireAsync(Guid venueId, CancellationToken cancellationToken)
    {
        Acquired.Add(venueId);

        return Task.FromResult<IVenueScheduleLockScope>(new Scope(this));
    }

    private sealed class Scope(FakeVenueScheduleLock owner) : IVenueScheduleLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            owner.Commits++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
