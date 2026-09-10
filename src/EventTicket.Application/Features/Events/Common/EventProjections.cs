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
            e.Category.Slug,
            e.VenueId,
            e.Venue!.Name,
            e.StartDate,
            e.EndDate,
            e.RegistrationStartDate,
            e.RegistrationEndDate,
            e.Capacity,
            e.Price,
            e.Status,
            e.RejectionReason,
            e.CoverImageUrl,
            e.PosterImageUrl);

    public static Expression<Func<Event, EventDetailDto>> ToDetail =>
        e => new EventDetailDto(
            e.Id,
            e.Title,
            e.Description,
            e.CoverImageUrl,
            e.PosterImageUrl,
            e.OrganizerId,
            e.Organizer!.Name,
            e.CategoryId,
            e.Category!.Name,
            e.Category.Slug,
            e.VenueId,
            e.Venue!.Name,
            e.Venue.Address,
            e.Venue.Capacity,
            e.StartDate,
            e.EndDate,
            e.RegistrationStartDate,
            e.RegistrationEndDate,
            e.Capacity,
            e.Price,
            e.Status,
            e.RejectionReason,
            // Ordered in the subquery so the same event always answers with the same list.
            // The order is the stored name's, not the vocabulary's - it is a set, and the
            // point here is determinism rather than presentation.
            e.RequiredFields
                .OrderBy(required => required.Field)
                .Select(required => required.Field)
                .ToList(),
            e.CreatedDate);
}
