using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Events.Dtos;

/// <summary>
/// One event on the organizer's report: what it could hold, what it gave away, who actually
/// came through the door, and what they thought of it afterwards.
///
/// <paramref name="SeatsTaken"/> counts the statuses that still hold a seat, which is the
/// same rule capacity is enforced with (<c>TicketRules.OccupiesSeat</c>) - so a row can never
/// show more seats taken than the capacity that was checked when they were issued.
/// </summary>
public sealed record EventReportRowDto(
    Guid EventId,
    string Title,
    EventStatus Status,
    DateTimeOffset StartDate,
    int Capacity,
    int SeatsTaken,
    int CheckedIn,
    int CancelledTickets,
    double FillRate,
    double TurnoutRate,
    int FeedbackCount,
    double AverageRating);
