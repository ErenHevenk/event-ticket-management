using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Was the production registration until ticket snapshots and the event's field set both
/// existed - see <c>TicketAttendeeDistributionSource</c>, which replaced it in
/// <c>DependencyInjection.cs</c>. Kept as a fixture: every event still looks like it asked
/// for nothing, which is Situation 101 exactly, and tests that want that state should
/// construct this rather than a mock that has to be told to return it.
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
