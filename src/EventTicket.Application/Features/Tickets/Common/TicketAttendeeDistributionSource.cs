using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// Reads what <see cref="EmptyAttendeeDistributionSource"/> stood in for: the event's own
/// required-field set (#77) and a snapshot per issued, non-cancelled ticket (#78). Replaces
/// that registration in <c>DependencyInjection.cs</c> now that both exist.
/// </summary>
public sealed class TicketAttendeeDistributionSource(IApplicationDbContext context)
    : IAttendeeDistributionSource
{
    public async Task<AttendeeDistributionInput> GetAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var requiredFields = await context.EventRequiredFields
            .AsNoTracking()
            .Where(field => field.EventId == eventId)
            .Select(field => field.Field)
            .ToListAsync(cancellationToken);

        var collectedMetrics = requiredFields
            .Select(ToChartableMetric)
            .Where(metric => metric is not null)
            .Select(metric => metric!.Value)
            .Distinct()
            .ToList();

        // Projected as the raw enum columns and turned into strings afterward, not inside
        // this Select - a converted enum column calling .ToString() inside a query that is
        // translated to SQL is exactly the trap docs/TESTING.md warns about: the in-memory
        // test provider would evaluate it happily, and a real Npgsql run might not.
        var rows = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == eventId && ticket.Status != TicketStatus.Cancelled)
            .Select(ticket => new
            {
                ticket.AttendeeGender,
                ticket.AttendeeDateOfBirth,
                ticket.AttendeeNationality
            })
            .ToListAsync(cancellationToken);

        var attendees = rows
            .Select(row => new AttendeeSnapshot(
                row.AttendeeGender?.ToString(),
                row.AttendeeDateOfBirth,
                row.AttendeeNationality?.ToString()))
            .ToList();

        return new AttendeeDistributionInput(collectedMetrics, attendees);
    }

    /// <summary>
    /// Three of the six attendee fields chart; the other three (name, name, the identity
    /// number) do not, and the identity number in particular must never reach this far - it
    /// is not aggregated, logged, or exported (ADR-0019 decision 5), and this mapping simply
    /// has no case that could carry it.
    /// </summary>
    private static CollectedAttendeeMetric? ToChartableMetric(AttendeeField field) => field switch
    {
        AttendeeField.Gender => CollectedAttendeeMetric.Gender,
        AttendeeField.DateOfBirth => CollectedAttendeeMetric.Age,
        AttendeeField.Nationality => CollectedAttendeeMetric.Nationality,
        _ => null
    };
}
