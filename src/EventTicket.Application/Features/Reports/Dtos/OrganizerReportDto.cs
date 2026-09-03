using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Reports.Dtos;

/// <summary>Totals across every event the caller runs, newest event first.</summary>
public sealed record OrganizerReportDto(
    int TotalEvents,
    int TotalTicketsIssued,
    int TotalCheckedIn,
    int TotalCapacity,
    double OverallOccupancyRatePercentage,
    double? AverageRating,
    int TotalFeedbackCount,
    IReadOnlyList<EventReportRowDto> Events);

/// <summary>One event's own numbers, the row a report table reads.</summary>
public sealed record EventReportRowDto(
    Guid EventId,
    string EventTitle,
    EventStatus Status,
    int Capacity,
    int TicketsIssued,
    int CheckedInCount,
    double OccupancyRatePercentage,
    double? AverageRating,
    int FeedbackCount);
