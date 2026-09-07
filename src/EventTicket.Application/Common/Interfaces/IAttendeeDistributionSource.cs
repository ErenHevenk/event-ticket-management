using EventTicket.Application.Features.CheckIn.Dtos;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Who is holding a seat at an event, and which of gender / age / nationality that event
/// asked registration to collect. Intern 4 charts from this; Intern 3 fills the snapshots
/// once they live on the ticket (#78). Until then the registered implementation reads the
/// field set and returns no attendees, so a collected metric is an empty pie rather than a
/// missing chart.
/// </summary>
public interface IAttendeeDistributionSource
{
    Task<AttendeeDistributionInput> GetAsync(Guid eventId, CancellationToken cancellationToken);
}

/// <summary>
/// One issued ticket's chartable facts. Nulls mean that field was not stored on this
/// ticket (the event did not ask, or Intern 3 has not snapshotted it yet). The identity
/// number is not on this record on purpose: if it can reach the aggregator, that is a
/// bug upstream.
/// </summary>
public sealed record AttendeeSnapshot(string? Gender, DateOnly? DateOfBirth, string? Nationality);

/// <summary>
/// The field set the event asked for, plus one snapshot per issued (non-cancelled) ticket.
/// </summary>
public sealed record AttendeeDistributionInput(
    IReadOnlyList<CollectedAttendeeMetric> CollectedMetrics,
    IReadOnlyList<AttendeeSnapshot> Attendees);
