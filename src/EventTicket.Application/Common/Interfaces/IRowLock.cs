namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Serializes writers that contend on one row, so a value a handler reads cannot be
/// invalidated by a request it never saw before it commits.
///
/// Two rules in this system are check-then-act without it, and both were caught the same
/// way - by racing them against a real database rather than by reading the code:
///
/// <list type="bullet">
///   <item>Rule 4, capacity: two registrations for one event both count the tickets, both
///   see a free seat, and both take it. The event row is what they contend on. See ADR-0300.</item>
///   <item>ADR-0201, the venue claim: two publishes into one room both read "no conflict"
///   and both write Published. They are two different event rows, so the venue row is the
///   only thing they both touch. See ADR-0203.</item>
///   <item>ADR-0100, refresh rotation: two requests presenting the same refresh token both
///   see it active and both rotate it, handing out two fresh pairs for one presented token.
///   The refresh token row is what they contend on. See PR #12 review.</item>
///   <item>ADR-0103, password reset: the same shape as refresh rotation - two requests
///   presenting the same reset token both see it active and both spend it. The reset token
///   row is what they contend on.</item>
/// </list>
///
/// Nothing in this interface says how the lock is taken; that is what lets a handler test
/// run against the in-memory provider, which has neither transactions nor row locks. What
/// the lock actually does can only be proven against a running PostgreSQL - see
/// docs/TESTING.md.
///
/// A method per lockable row rather than a table name and an id: which rows this application
/// serializes on is worth being able to read off the interface, and each one has a different
/// reason that belongs next to it.
/// </summary>
public interface IRowLock
{
    /// <summary>Locks the event, for anything that counts seats against its capacity.</summary>
    Task<IRowLockScope> OnEventAsync(Guid eventId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks several events at once, in one transaction - a checkout spanning more than one
    /// event needs every line's capacity to hold for the same commit, not one lock per line
    /// (a second <see cref="OnEventAsync"/> on the same <c>DbContext</c> cannot open a second
    /// transaction underneath the first).
    ///
    /// Always locks in ascending id order regardless of the order <paramref name="eventIds"/>
    /// arrives in. Two checkouts sharing two events lock them in the same order this way, so
    /// neither can hold what the other is waiting for - the standard fix for a multi-row lock
    /// deadlock, and worth stating here rather than leaving it to whichever caller happens to
    /// list its events in a consistent order by accident.
    /// </summary>
    Task<IRowLockScope> OnEventsAsync(IReadOnlyList<Guid> eventIds, CancellationToken cancellationToken);

    /// <summary>Locks the venue, for anything that claims its schedule.</summary>
    Task<IRowLockScope> OnVenueAsync(Guid venueId, CancellationToken cancellationToken);

    /// <summary>Locks the refresh token, for rotating it.</summary>
    Task<IRowLockScope> OnRefreshTokenAsync(Guid refreshTokenId, CancellationToken cancellationToken);

    /// <summary>Locks the password reset token, for spending it.</summary>
    Task<IRowLockScope> OnPasswordResetTokenAsync(Guid passwordResetTokenId, CancellationToken cancellationToken);
}

/// <summary>
/// The held lock. Commit it once the write is saved; disposing without committing rolls the
/// transaction back, which is also what happens if a handler throws before reaching commit.
/// </summary>
public interface IRowLockScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
