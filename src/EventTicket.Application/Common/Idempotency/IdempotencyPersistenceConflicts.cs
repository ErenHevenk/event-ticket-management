using EventTicket.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Common.Idempotency;

/// <summary>
/// Maps a lost race to claim the same key to the same refusal the sequential path already
/// uses - two requests reading "not claimed yet" and both inserting, the same shape
/// <c>WaitlistPersistenceConflicts</c> and <c>CheckInPersistenceConflicts</c> already handle
/// for their own unique indexes.
/// </summary>
internal static class IdempotencyPersistenceConflicts
{
    public static ConflictException? MapDuplicateClaimRace(Exception exception) =>
        exception switch
        {
            DbUpdateException dbUpdate when IsUniqueConstraintViolation(dbUpdate) => InFlight(),
            _ => null
        };

    private static ConflictException InFlight() =>
        new(
            "This request is already being processed. Please wait a moment before retrying.",
            IdempotencyErrorCodes.InFlight);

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
