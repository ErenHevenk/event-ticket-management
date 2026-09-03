using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerReport;

public sealed class GetOrganizerReportQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetOrganizerReportQuery, OrganizerReportDto>
{
    public async Task<OrganizerReportDto> Handle(
        GetOrganizerReportQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var events = context.Events.AsNoTracking();

        // Rule 11: an organizer reports on their own, an admin on all of them.
        if (currentUser.Role is not UserRole.Admin)
        {
            events = events.Where(e => e.OrganizerId == userId);
        }

        if (request.Status is { } status)
        {
            events = events.Where(e => e.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // ADR-0200.
            var term = request.Search.Trim().ToLowerInvariant();
            events = events.Where(e => e.Title.ToLower().Contains(term));
        }

        var totalCount = await events.CountAsync(cancellationToken);

        // Newest event first. The grid next door orders by CreatedDate because it is a
        // work queue; a report is read as a history, so it goes by when the event happened.
        var page = await events
            .OrderByDescending(e => e.StartDate)
            .ThenBy(e => e.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(e => new EventRow(e.Id, e.Title, e.Status, e.StartDate, e.Capacity))
            .ToListAsync(cancellationToken);

        var rows = await ComposeRowsAsync(page, cancellationToken);
        var totals = await ComposeTotalsAsync(events, totalCount, cancellationToken);

        return new OrganizerReportDto(rows, request.Page, request.PageSize, totalCount, totals);
    }

    /// <summary>
    /// Fills in the numbers for the events on this page: two grouped round trips for the
    /// whole page rather than a pair per row.
    /// </summary>
    private async Task<List<EventReportRowDto>> ComposeRowsAsync(
        List<EventRow> page,
        CancellationToken cancellationToken)
    {
        if (page.Count == 0)
        {
            return [];
        }

        var pageIds = page.Select(e => e.Id).ToList();

        // Grouped by status rather than filtered by it, so the seat rule stays in
        // TicketRules and is applied once, below, instead of being restated as a LINQ
        // predicate that has to survive translation.
        var ticketBuckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => pageIds.Contains(ticket.EventId))
            .GroupBy(ticket => new { ticket.EventId, ticket.Status })
            .Select(group => new StatusBucket(group.Key.EventId, group.Key.Status, group.Count()))
            .ToListAsync(cancellationToken);

        var feedbackBuckets = await context.Feedbacks
            .AsNoTracking()
            .Where(feedback => pageIds.Contains(feedback.EventId))
            .GroupBy(feedback => feedback.EventId)
            .Select(group => new RatingBucket(
                group.Key,
                group.Count(),
                group.Sum(feedback => feedback.Rating)))
            .ToListAsync(cancellationToken);

        return [.. page.Select(e =>
        {
            var buckets = ticketBuckets.Where(bucket => bucket.EventId == e.Id).ToList();
            var ratings = feedbackBuckets.FirstOrDefault(bucket => bucket.EventId == e.Id);

            var seatsTaken = SeatsTaken(buckets);
            var checkedIn = CountOf(buckets, TicketStatus.CheckedIn);
            var cancelled = CountOf(buckets, TicketStatus.Cancelled);

            return new EventReportRowDto(
                e.Id,
                e.Title,
                e.Status,
                e.StartDate,
                e.Capacity,
                seatsTaken,
                checkedIn,
                cancelled,
                ReportRates.Fill(seatsTaken, e.Capacity),
                ReportRates.Turnout(checkedIn, seatsTaken),
                ratings?.Count ?? 0,
                ReportRates.AverageRating(ratings?.Sum ?? 0, ratings?.Count ?? 0));
        })];
    }

    /// <summary>
    /// The totals, aggregated in the database over every event the filters matched - not
    /// over the page above. A report whose totals only added up the rows somebody happened
    /// to be looking at would be wrong exactly when it matters, and right on any set small
    /// enough to fit one page, which is how it would escape notice.
    /// </summary>
    private async Task<OrganizerReportTotalsDto> ComposeTotalsAsync(
        IQueryable<Event> events,
        int eventCount,
        CancellationToken cancellationToken)
    {
        // SUM over no rows is NULL in SQL, not 0, so the cast keeps an organizer with no
        // events yet out of an exception.
        var capacity = await events.SumAsync(e => (int?)e.Capacity, cancellationToken) ?? 0;

        var eventIds = events.Select(e => e.Id);

        var ticketBuckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => eventIds.Contains(ticket.EventId))
            .GroupBy(ticket => ticket.Status)
            .Select(group => new StatusBucket(Guid.Empty, group.Key, group.Count()))
            .ToListAsync(cancellationToken);

        var ratings = await context.Feedbacks
            .AsNoTracking()
            .Where(feedback => eventIds.Contains(feedback.EventId))
            .GroupBy(feedback => 1)
            .Select(group => new RatingBucket(
                Guid.Empty,
                group.Count(),
                group.Sum(feedback => feedback.Rating)))
            .FirstOrDefaultAsync(cancellationToken);

        var seatsTaken = SeatsTaken(ticketBuckets);
        var checkedIn = CountOf(ticketBuckets, TicketStatus.CheckedIn);
        var cancelled = CountOf(ticketBuckets, TicketStatus.Cancelled);

        return new OrganizerReportTotalsDto(
            eventCount,
            capacity,
            seatsTaken,
            checkedIn,
            cancelled,
            ReportRates.Fill(seatsTaken, capacity),
            ReportRates.Turnout(checkedIn, seatsTaken),
            ratings?.Count ?? 0,
            ReportRates.AverageRating(ratings?.Sum ?? 0, ratings?.Count ?? 0));
    }

    /// <summary>Rule 4's definition of a held seat, applied once to already-counted rows.</summary>
    private static int SeatsTaken(IEnumerable<StatusBucket> buckets) =>
        buckets.Where(bucket => TicketRules.OccupiesSeat(bucket.Status)).Sum(bucket => bucket.Count);

    private static int CountOf(IEnumerable<StatusBucket> buckets, TicketStatus status) =>
        buckets.FirstOrDefault(bucket => bucket.Status == status)?.Count ?? 0;

    private sealed record EventRow(
        Guid Id, string Title, EventStatus Status, DateTimeOffset StartDate, int Capacity);

    private sealed record StatusBucket(Guid EventId, TicketStatus Status, int Count);

    private sealed record RatingBucket(Guid EventId, int Count, int Sum);
}
