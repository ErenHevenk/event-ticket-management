using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Common;

/// <summary>
/// The double-booking check: is anything already standing in this room at this time?
///
/// Three handlers ask it - create, update and publish - so it lives here rather than being
/// written out three times with three chances to get the boundary wrong.
/// </summary>
internal static class VenueAvailability
{
    /// <summary>
    /// The first event that collides, or null when the room is free. Returning the event
    /// rather than a bool lets the caller name it in the error, which is the difference
    /// between "the venue is busy" and something an organizer can act on.
    /// </summary>
    /// <param name="excludingEventId">
    /// The event being edited, so it does not collide with itself.
    /// </param>
    public static async Task<Event?> FindConflictAsync(
        IApplicationDbContext context,
        Guid venueId,
        DateTimeOffset startDate,
        DateTimeOffset endDate,
        Guid? excludingEventId,
        CancellationToken cancellationToken)
    {
        var query = context.Events
            .AsNoTracking()
            .Where(e => e.VenueId == venueId);

        if (excludingEventId is { } id)
        {
            query = query.Where(e => e.Id != id);
        }

        // These two lines say what EventRules.HoldsTheVenue and EventRules.Overlaps say. They
        // are spelled out because neither can be translated to SQL, which means they can drift
        // apart from the rules they mirror. Two handler tests pin them together: one proves a
        // draft does not block, and one proves back-to-back events do not collide.
        query = query.Where(e => e.Status != EventStatus.Draft && e.Status != EventStatus.Cancelled);
        query = query.Where(e => e.StartDate < endDate && startDate < e.EndDate);

        return await query
            .OrderBy(e => e.StartDate)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
