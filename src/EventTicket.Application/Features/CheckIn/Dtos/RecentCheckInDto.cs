namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>One row in the live feed of people who just came through the door.</summary>
public sealed record RecentCheckInDto(
    Guid CheckInId,
    string ParticipantName,
    string TicketNumber,
    DateTimeOffset CheckedInDate);
