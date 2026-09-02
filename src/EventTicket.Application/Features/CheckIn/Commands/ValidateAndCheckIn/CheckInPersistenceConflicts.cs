using EventTicket.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;

/// <summary>
/// Maps the database-level outcomes of a simultaneous double scan to the same refusal the
/// sequential path already uses, so the door staff see one message for one situation.
/// </summary>
internal static class CheckInPersistenceConflicts
{
    public static ConflictException? MapDoubleScanRace(Exception exception) =>
        exception switch
        {
            DbUpdateConcurrencyException => AlreadyCheckedIn(),
            DbUpdateException dbUpdate when IsUniqueConstraintViolation(dbUpdate) => AlreadyCheckedIn(),
            _ => null
        };

    private static ConflictException AlreadyCheckedIn() =>
        new(
            "This ticket has already been checked in.",
            CheckInErrorCodes.TicketAlreadyCheckedIn);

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
