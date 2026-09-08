using EventTicket.Application.Features.CheckIn.Dtos;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Who is holding a seat at an event, and which of gender / age / nationality that event
/// asked registration to collect. Intern 4 charts from this. Until Intern 3 snapshots
/// those fields onto the ticket (#78), the registered implementation reads them from the
/// account that holds the seat. A collected metric with nobody registered is still an
/// empty pie rather than a missing chart.
/// </summary>
public interface IAttendeeDistributionSource
{
    Task<AttendeeDistributionInput> GetAsync(Guid eventId, CancellationToken cancellationToken);
}

/// <summary>
/// One issued ticket's chartable facts. Nulls mean that field was not stored on the
/// holder (or, later, on the ticket snapshot). The identity number is not on this
/// record on purpose: if it can reach the aggregator, that is a bug upstream.
/// </summary>
public sealed record AttendeeSnapshot(string? Gender, DateOnly? DateOfBirth, string? Nationality);

/// <summary>
/// The field set the event asked for, plus one snapshot per issued (non-cancelled) ticket.
/// </summary>
public sealed record AttendeeDistributionInput(
    IReadOnlyList<CollectedAttendeeMetric> CollectedMetrics,
    IReadOnlyList<AttendeeSnapshot> Attendees);
