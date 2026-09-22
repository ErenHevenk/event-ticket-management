using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Reports.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Reports.Queries.GetOrganizerReport;

public sealed class GetOrganizerReportQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ITicketRevenueSource revenue)
    : IRequestHandler<GetOrganizerReportQuery, OrganizerReportDto>
{
    public async Task<OrganizerReportDto> Handle(
        GetOrganizerReportQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // ADR-0511. A called-off event is off the report the same way it is off every other
        // screen — no tombstone row, and its seats and takings do not enter the totals.
        var eventsQuery = context.Events.AsNoTracking()
            .Where(@event => @event.Status != EventStatus.Cancelled);

        // Rule 11: an organizer sees their own, an admin sees all of them.
        if (currentUser.Role is not UserRole.Admin)
        {
            eventsQuery = eventsQuery.Where(@event => @event.OrganizerId == userId);
        }

        var events = await eventsQuery
            .OrderByDescending(@event => @event.CreatedDate)
            .ThenBy(@event => @event.Id)
            .Select(@event => new
            {
                @event.Id,
                @event.Title,
                @event.Status,
                @event.Capacity,
                @event.CategoryId,
                CategoryName = @event.Category!.Name,
                CategorySlug = @event.Category.Slug
            })
            .ToListAsync(cancellationToken);

        if (events.Count == 0)
        {
            return new OrganizerReportDto(0, 0, 0, 0, 0d, null, 0, 0.00m, [], []);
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

        var paid = await revenue.SumPaidForEventsAsync(eventIds, cancellationToken);

        var rows = new List<EventReportRowDto>(events.Count);

        // Only events that ever opened for registration count toward overall occupancy - a
        // Draft has never had the chance to sell a seat, so including it would just drag the
        // figure toward zero for no reason related to how the organizer's events perform.
        // Summed, then divided once, not averaged per event - the same reason the rating
        // below is weighted by review rather than by event: a 4-seat event and a 200-seat
        // event should not get an equal vote in one organizer-wide figure. countedCapacity
        // is also returned as TotalCapacity, so a caller can check the percentage against
        // TotalCheckedIn themselves instead of taking it on faith - the exact gap #56 found.
        var countedCapacity = 0;
        var countedCheckedIn = 0;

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

            // Draft never opened for sale. Cancelled is already excluded from the query
            // (ADR-0511); the same clause keeps a called-off row out of the denominator
            // if one is ever handed to this loop.
            if (@event.Status is not (EventStatus.Draft or EventStatus.Cancelled))
            {
                countedCapacity += @event.Capacity;
                countedCheckedIn += checkedIn;
            }

            var feedback = feedbackBuckets.FirstOrDefault(bucket => bucket.EventId == @event.Id);

            // Null, not zero - no reviews yet is not the same claim as a one-star average.
            var averageRating = feedback is null
                ? (double?)null
                : Math.Round((double)feedback.Sum / feedback.Count, 2, MidpointRounding.AwayFromZero);

            paid.TryGetValue(@event.Id, out var gross);

            rows.Add(new EventReportRowDto(
                @event.Id,
                @event.Title,
                @event.Status,
                @event.Capacity,
                issued,
                checkedIn,
                occupancy,
                averageRating,
                feedback?.Count ?? 0,
                gross));
        }

        var totalFeedbackCount = feedbackBuckets.Sum(bucket => bucket.Count);

        var overallOccupancy = countedCapacity == 0
            ? 0d
            : Math.Round(100d * countedCheckedIn / countedCapacity, 1, MidpointRounding.AwayFromZero);

        // Weighted across every individual review, not an average of each event's own average -
        // one event with 200 reviews should not count the same as another with 2. Null, not
        // zero, when nobody has rated anything - a 0 average would read as a real one-star
        // rating rather than the absence of one.
        var averageRatingOverall = totalFeedbackCount == 0
            ? (double?)null
            : Math.Round(
                feedbackBuckets.Sum(bucket => (double)bucket.Sum) / totalFeedbackCount,
                2,
                MidpointRounding.AwayFromZero);

        var byEvent = rows.ToDictionary(row => row.EventId);

        var categories = events
            .GroupBy(@event => (@event.CategoryId, @event.CategoryName, @event.CategorySlug))
            .Select(group => new CategoryReportRowDto(
                group.Key.CategoryId,
                group.Key.CategoryName,
                group.Key.CategorySlug,
                group.Sum(@event => byEvent[@event.Id].TicketsIssued),
                group.Sum(@event => byEvent[@event.Id].GrossRevenue)))
            .OrderBy(category => category.CategoryName)
            .ThenBy(category => category.CategoryId)
            .ToList();

        return new OrganizerReportDto(
            events.Count,
            rows.Sum(row => row.TicketsIssued),
            rows.Sum(row => row.CheckedInCount),
            countedCapacity,
            overallOccupancy,
            averageRatingOverall,
            totalFeedbackCount,
            rows.Sum(row => row.GrossRevenue),
            categories,
            rows);
    }
}
