namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Serializes concurrent registrations for the same event so the capacity count a handler
/// reads afterward cannot be invalidated by another request before it commits. A real
/// implementation takes a row lock inside a transaction; nothing about the interface says how,
/// which is what lets a handler test run against the in-memory provider with a no-op fake.
/// </summary>
public interface IEventCapacityLock
{
    Task<IEventCapacityLockScope> AcquireAsync(Guid eventId, CancellationToken cancellationToken);
}

/// <summary>
/// The held lock. Commit it once the ticket is saved; disposing without committing rolls the
/// transaction back, which is also what happens if a handler throws before reaching commit.
/// </summary>
public interface IEventCapacityLockScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
