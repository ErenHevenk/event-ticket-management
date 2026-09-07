using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Reads the event's required-field set so Situation 101 is real. Attendees stay empty
/// until Intern 3's ticket snapshots exist, so a collected metric is an empty pie
/// ("nobody registered") rather than a missing chart. Intern 3 replaces this
/// registration; last <c>AddScoped</c> in Infrastructure wins.
/// </summary>
public sealed class EmptyAttendeeDistributionSource(IApplicationDbContext context)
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

        return new AttendeeDistributionInput(metrics, []);
    }
}
