using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Common.Persistence;

/// <summary>
/// Whether a failed save was a unique index refusing a second row, without Application taking
/// a dependency on Npgsql: PostgreSQL reports SQLSTATE 23505 on the provider's inner exception,
/// and this reads it by name.
///
/// The same check <c>CheckInPersistenceConflicts</c> already makes privately for the double
/// scan; kept here so the next caller does not copy it a third time.
/// </summary>
public static class UniqueConstraintViolation
{
    private const string UniqueViolationSqlState = "23505";

    public static bool IsCausedBy(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            var sqlState = inner.GetType().GetProperty("SqlState")?.GetValue(inner) as string;
            if (sqlState is UniqueViolationSqlState)
            {
                return true;
            }
        }

        return false;
    }
}
