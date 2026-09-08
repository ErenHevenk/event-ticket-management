using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Situation 101 from the event's required-field set, and one snapshot per seat still held.
/// Gender, date of birth and nationality come from the account that holds the ticket —
/// that is what registration stored until Intern 3 snapshots them onto the ticket itself
/// (#78). A friend with different details is that PR; cancelled tickets are not a seat.
/// The identity number is never selected.
/// </summary>
public sealed class RegisteredAttendeeDistributionSource(IApplicationDbContext context)
    : IAttendeeDistributionSource
{
    /// <summary>
    /// Chartable members in the contract order: Gender, Age, Nationality.
    /// FirstName, Surname and IdNumber are collected but never aggregated.
    /// </summary>
    private static readonly (AttendeeField Field, CollectedAttendeeMetric Metric)[] Chartable =
    [
        (AttendeeField.Gender, CollectedAttendeeMetric.Gender),
        (AttendeeField.DateOfBirth, CollectedAttendeeMetric.Age),
        (AttendeeField.Nationality, CollectedAttendeeMetric.Nationality)
    ];

    public async Task<AttendeeDistributionInput> GetAsync(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var asked = await context.EventRequiredFields
            .AsNoTracking()
            .Where(row => row.EventId == eventId)
            .Select(row => row.Field)
            .ToListAsync(cancellationToken);

        var askedSet = asked.ToHashSet();
        var metrics = Chartable
            .Where(pair => askedSet.Contains(pair.Field))
            .Select(pair => pair.Metric)
            .ToArray();

        var holders = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == eventId && ticket.Status != TicketStatus.Cancelled)
            .Select(ticket => new
            {
                ticket.User!.Gender,
                ticket.User.DateOfBirth,
                ticket.User.Nationality
            })
            .ToListAsync(cancellationToken);

        var attendees = holders
            .Select(holder => new AttendeeSnapshot(
                holder.Gender?.ToString(),
                holder.DateOfBirth,
                holder.Nationality?.ToString()))
            .ToArray();

        return new AttendeeDistributionInput(metrics, attendees);
    }
}
