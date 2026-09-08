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
    decimal TotalGrossRevenue,
    IReadOnlyList<CategoryReportRowDto> Categories,
    IReadOnlyList<EventReportRowDto> Events);

/// <summary>
/// Seats held and what they paid, rolled up by the event's category. Money is
/// <c>Ticket.PricePaid</c>, never <c>Event.Price × count</c> (ADR-0020 §1).
/// </summary>
public sealed record CategoryReportRowDto(
    Guid CategoryId,
    string CategoryName,

    /// <summary>
    /// The category's machine key, or null if an Admin added it. Same field as the event
    /// shapes, for the same reason (ADR-0208): the table resolves <c>category.{slug}</c>
    /// and falls back to <see cref="CategoryName"/>.
    /// </summary>
    string? CategorySlug,
    int TicketsSold,
    decimal GrossRevenue);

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
    int FeedbackCount,
    decimal GrossRevenue);
