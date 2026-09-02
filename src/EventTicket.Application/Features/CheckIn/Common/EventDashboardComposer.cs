using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Builds the dashboard payload from the current rows. Used by the initial load query and
/// by the check-in command after it commits, so the HTTP body and the SignalR push cannot
/// drift from each other.
/// </summary>
internal static class EventDashboardComposer
{
    public const int RecentCheckInLimit = 20;

    public static async Task<EventDashboardMetricsDto> ComposeAsync(
        IApplicationDbContext context,
        Event @event,
        CancellationToken cancellationToken)
    {
        var buckets = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == @event.Id)
            .GroupBy(ticket => ticket.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var issued = buckets
            .Where(bucket => TicketRules.OccupiesSeat(bucket.Status))
            .Sum(bucket => bucket.Count);

        var checkedIn = buckets
            .FirstOrDefault(bucket => bucket.Status == TicketStatus.CheckedIn)
            ?.Count ?? 0;

        var remaining = issued - checkedIn;
        var occupancy = @event.Capacity == 0
            ? 0d
            : Math.Round(
                100d * checkedIn / @event.Capacity,
                1,
                MidpointRounding.AwayFromZero);

        var recent = await context.CheckIns
            .AsNoTracking()
            .Where(checkIn => checkIn.Ticket!.EventId == @event.Id)
            .OrderByDescending(checkIn => checkIn.CheckedInDate)
            .ThenByDescending(checkIn => checkIn.Id)
            .Take(RecentCheckInLimit)
            .Select(checkIn => new RecentCheckInDto(
                checkIn.Id,
                checkIn.Ticket!.User!.Name,
                checkIn.Ticket.TicketNumber,
                checkIn.CheckedInDate))
            .ToListAsync(cancellationToken);

        return new EventDashboardMetricsDto(
            @event.Id,
            @event.Title,
            @event.Capacity,
            issued,
            checkedIn,
            remaining,
            occupancy,
            recent);
    }
}
