using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// A lock that locks nothing. The in-memory provider has no row to lock and no transaction
/// to hold one in, so handler tests exercise the counting and threshold logic on its own -
/// the row lock itself is verified by hand against real PostgreSQL, see docs/TESTING.md.
/// </summary>
public sealed class FakeEventCapacityLock : IEventCapacityLock
{
    public Task<IEventCapacityLockScope> AcquireAsync(Guid eventId, CancellationToken cancellationToken) =>
        Task.FromResult<IEventCapacityLockScope>(new NoopScope());

    private sealed class NoopScope : IEventCapacityLockScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
