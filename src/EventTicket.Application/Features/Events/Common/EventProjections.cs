using System.Linq.Expressions;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;

namespace EventTicket.Application.Features.Events.Common;

/// <summary>
/// The two shapes an event is read into, written once.
///
/// They are expressions rather than methods so EF composes them into the SQL and fetches
/// only these columns. Repeating a twenty-field projection in five handlers is how two of
/// them quietly end up returning different things.
/// </summary>
internal static class EventProjections
{
    public static Expression<Func<Event, EventListItemDto>> ToListItem =>
        e => new EventListItemDto(
            e.Id,
            e.Title,
            e.CategoryId,
            e.Category!.Name,
            e.VenueId,
            e.Venue!.Name,
            e.StartDate,
            e.EndDate,
            e.RegistrationStartDate,
            e.RegistrationEndDate,
            e.Capacity,
            e.Status,
            e.RejectionReason,
            e.ImageUrl);

    public static Expression<Func<Event, EventDetailDto>> ToDetail =>
        e => new EventDetailDto(
            e.Id,
            e.Title,
            e.Description,
            e.ImageUrl,
            e.OrganizerId,
            e.Organizer!.Name,
            e.CategoryId,
            e.Category!.Name,
            e.VenueId,
            e.Venue!.Name,
            e.Venue.Address,
            e.Venue.Capacity,
            e.StartDate,
            e.EndDate,
            e.RegistrationStartDate,
            e.RegistrationEndDate,
            e.Capacity,
            e.Status,
            e.RejectionReason,
            e.CreatedDate);
}
