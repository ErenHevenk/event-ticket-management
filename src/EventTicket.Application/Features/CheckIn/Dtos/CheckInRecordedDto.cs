namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>The <c>CheckInRecorded</c> hub payload: one admission, for the live feed.</summary>
public sealed record CheckInRecordedDto(
    Guid CheckInId,
    Guid EventId,
    string ParticipantName,
    string TicketNumber,
    DateTimeOffset CheckedInDate);
