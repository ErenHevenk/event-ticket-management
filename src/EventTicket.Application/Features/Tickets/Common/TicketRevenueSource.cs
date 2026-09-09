using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// Reads what <c>EmptyTicketRevenueSource</c> stood in for: <c>Ticket.PricePaid</c>, summed
/// only where the ticket still occupies a seat (ADR-0020 §1, ADR-0307). Replaces that
/// registration in <c>DependencyInjection.cs</c> now that the column exists.
/// </summary>
public sealed class TicketRevenueSource(IApplicationDbContext context) : ITicketRevenueSource
{
    public async Task<decimal> SumPaidForEventAsync(Guid eventId, CancellationToken cancellationToken)
    {
        // Grouped by the raw status column and filtered with TicketRules.OccupiesSeat
        // afterward, in memory - the same split GetEventDashboardRevenueQueryHandler already
        // uses for the seat count, and for the same reason: a domain-rule method call has no
        // SQL translation to fall back on.
        var buckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == eventId)
            .GroupBy(ticket => ticket.Status)
            .Select(group => new { Status = group.Key, Gross = group.Sum(ticket => ticket.PricePaid) })
            .ToListAsync(cancellationToken);

        return buckets
            .Where(bucket => TicketRules.OccupiesSeat(bucket.Status))
            .Sum(bucket => bucket.Gross);
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> SumPaidForEventsAsync(
        IReadOnlyList<Guid> eventIds,
        CancellationToken cancellationToken)
    {
        var buckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => eventIds.Contains(ticket.EventId))
            .GroupBy(ticket => new { ticket.EventId, ticket.Status })
            .Select(group => new { group.Key.EventId, group.Key.Status, Gross = group.Sum(ticket => ticket.PricePaid) })
            .ToListAsync(cancellationToken);

        // Only events with at least one occupying ticket get a key - callers already read
        // this with TryGetValue (GetOrganizerReportQueryHandler), so a missing key and a
        // present key mapped to 0 mean the same thing to them.
        return buckets
            .Where(bucket => TicketRules.OccupiesSeat(bucket.Status))
            .GroupBy(bucket => bucket.EventId)
            .ToDictionary(group => group.Key, group => group.Sum(bucket => bucket.Gross));
    }
}
