namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Serializes concurrent claims on the same venue, so the double-booking check a handler
/// makes cannot be invalidated by another request before it commits. A real implementation
/// takes a row lock inside a transaction; nothing about the interface says how, which is
/// what lets a handler test run against the in-memory provider with a no-op fake.
///
/// This is the same mechanism as <see cref="IEventCapacityLock"/> pointed at a different
/// row. The two are worth folding into one abstraction once both have landed.
/// </summary>
public interface IVenueScheduleLock
{
    Task<IVenueScheduleLockScope> AcquireAsync(Guid venueId, CancellationToken cancellationToken);
}

/// <summary>
/// The held lock. Commit it once the event is saved; disposing without committing rolls the
/// transaction back, which is also what happens if a handler throws before reaching commit.
/// </summary>
public interface IVenueScheduleLockScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
