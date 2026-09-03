using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Reports.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Reports.Queries.GetOrganizerReport;

public sealed class GetOrganizerReportQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetOrganizerReportQuery, OrganizerReportDto>
{
    public async Task<OrganizerReportDto> Handle(
        GetOrganizerReportQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var eventsQuery = context.Events.AsNoTracking();

        // Rule 11: an organizer sees their own, an admin sees all of them.
        if (currentUser.Role is not UserRole.Admin)
        {
            eventsQuery = eventsQuery.Where(@event => @event.OrganizerId == userId);
        }

        var events = await eventsQuery
            .OrderByDescending(@event => @event.CreatedDate)
            .ThenBy(@event => @event.Id)
            .Select(@event => new { @event.Id, @event.Title, @event.Status, @event.Capacity })
            .ToListAsync(cancellationToken);

        if (events.Count == 0)
        {
            return new OrganizerReportDto(0, 0, 0, 0d, 0d, 0, []);
        }

        var eventIds = events.Select(@event => @event.Id).ToList();

        // One grouped round trip instead of one per event.
        var ticketBuckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => eventIds.Contains(ticket.EventId))
            .GroupBy(ticket => new { ticket.EventId, ticket.Status })
            .Select(group => new { group.Key.EventId, group.Key.Status, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var feedbackBuckets = await context.Feedbacks
            .AsNoTracking()
            .Where(feedback => eventIds.Contains(feedback.EventId))
            .GroupBy(feedback => feedback.EventId)
            .Select(group => new { EventId = group.Key, Count = group.Count(), Sum = group.Sum(f => f.Rating) })
            .ToListAsync(cancellationToken);

        var rows = new List<EventReportRowDto>(events.Count);

        // Only events that ever opened for registration count toward the occupancy average -
        // a Draft has never had the chance to sell a seat, so including it would just drag
        // the figure toward zero for no reason related to how the organizer's events perform.
        var occupancyRates = new List<double>();

        foreach (var @event in events)
        {
            var buckets = ticketBuckets.Where(bucket => bucket.EventId == @event.Id).ToList();

            var issued = buckets
                .Where(bucket => TicketRules.OccupiesSeat(bucket.Status))
                .Sum(bucket => bucket.Count);

            var checkedIn = buckets
                .FirstOrDefault(bucket => bucket.Status == TicketStatus.CheckedIn)
                ?.Count ?? 0;

            // Same formula as EventDashboardComposer - a door check-in rate, not seats held -
            // so this figure agrees with what the live dashboard already reports for the
            // same event.
            var occupancy = @event.Capacity == 0
                ? 0d
                : Math.Round(100d * checkedIn / @event.Capacity, 1, MidpointRounding.AwayFromZero);

            if (@event.Status != EventStatus.Draft)
            {
                occupancyRates.Add(occupancy);
            }

            var feedback = feedbackBuckets.FirstOrDefault(bucket => bucket.EventId == @event.Id);

            // Null, not zero - no reviews yet is not the same claim as a one-star average.
            var averageRating = feedback is null
                ? (double?)null
                : Math.Round((double)feedback.Sum / feedback.Count, 2, MidpointRounding.AwayFromZero);

            rows.Add(new EventReportRowDto(
                @event.Id,
                @event.Title,
                @event.Status,
                @event.Capacity,
                issued,
                checkedIn,
                occupancy,
                averageRating,
                feedback?.Count ?? 0));
        }

        var totalFeedbackCount = feedbackBuckets.Sum(bucket => bucket.Count);

        var averageOccupancy = occupancyRates.Count == 0
            ? 0d
            : Math.Round(occupancyRates.Average(), 1, MidpointRounding.AwayFromZero);

        // Weighted across every individual review, not an average of each event's own average -
        // one event with 200 reviews should not count the same as another with 2.
        var averageRatingOverall = totalFeedbackCount == 0
            ? 0d
            : Math.Round(
                feedbackBuckets.Sum(bucket => (double)bucket.Sum) / totalFeedbackCount,
                2,
                MidpointRounding.AwayFromZero);

        return new OrganizerReportDto(
            events.Count,
            rows.Sum(row => row.TicketsIssued),
            rows.Sum(row => row.CheckedInCount),
            averageOccupancy,
            averageRatingOverall,
            totalFeedbackCount,
            rows);
    }
}
