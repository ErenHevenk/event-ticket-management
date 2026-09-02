namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>
/// The counters on the organizer live dashboard. The same shape is used for the initial
/// HTTP load and for every <c>DashboardUpdated</c> push, so the screen does not have two
/// models of the same numbers.
/// </summary>
public sealed record EventDashboardMetricsDto(
    Guid EventId,
    string EventTitle,
    int TotalCapacity,
    int TotalTicketsIssued,
    int CheckedInCount,
    int RemainingAttendees,
    double OccupancyRatePercentage,
    IReadOnlyList<RecentCheckInDto> RecentCheckIns);
