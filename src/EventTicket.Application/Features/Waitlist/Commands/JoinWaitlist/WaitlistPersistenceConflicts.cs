using EventTicket.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;

/// <summary>
/// Maps the database-level outcome of two simultaneous joins racing each other to the same
/// refusal the sequential check above already uses, so a client sees one message for one
/// fact regardless of which path caught it - the same shape
/// <c>CheckInPersistenceConflicts</c> uses for a double scan.
///
/// <c>ux_waitlist_entries_event_user</c> already makes a second row for the same event and
/// user impossible at the database level; this only decides what the loser of that race is
/// told, not whether the race is safe - it already was.
/// </summary>
internal static class WaitlistPersistenceConflicts
{
    public static ConflictException? MapDuplicateJoinRace(Exception exception) =>
        exception switch
        {
            DbUpdateException dbUpdate when IsUniqueConstraintViolation(dbUpdate) => AlreadyWaiting(),
            _ => null
        };

    private static ConflictException AlreadyWaiting() =>
        new(
            "You are already on the waitlist for this event.",
            WaitlistErrorCodes.AlreadyWaiting);

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            // Application stays provider-agnostic; Postgres reports 23505 on the inner exception.
            var sqlState = inner.GetType().GetProperty("SqlState")?.GetValue(inner) as string;
            if (sqlState is "23505")
            {
                return true;
            }
        }

        return false;
    }
}
