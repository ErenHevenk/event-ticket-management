namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>
/// Which of the three chartable metrics an event asked registration to collect.
/// The identity number is deliberately absent: it is never aggregated (ADR-0019 / #75).
/// </summary>
public enum CollectedAttendeeMetric
{
    Gender,
    Age,
    Nationality
}

/// <summary>
/// Counts for one pie chart. A chart is present only when that metric is in the event's
/// field set (Situation 101): an event that never asked for nationality has no nationality
/// chart, not an empty one.
/// </summary>
public sealed record DistributionChartDto(
    CollectedAttendeeMetric Metric,
    string Title,
    IReadOnlyList<DistributionSliceDto> Slices);

/// <summary>
/// One slice of a distribution. <see cref="Key"/> is the stable vocabulary entry
/// (e.g. <c>PreferNotToSay</c>, <c>Age25to34</c>, <c>Turkiye</c>); <see cref="Label"/> is
/// what the dashboard prints. Zero-count entries are omitted so the pie is readable.
/// </summary>
public sealed record DistributionSliceDto(string Key, string Label, int Count);

/// <summary>
/// The registration distributions for one event, as of this request. They describe
/// everyone holding a seat, not who has been checked in, and they are not pushed over
/// SignalR until Intern 3 and Intern 4 agree that registration should broadcast.
/// </summary>
public sealed record EventDashboardDistributionsDto(
    Guid EventId,
    IReadOnlyList<DistributionChartDto> Charts);
