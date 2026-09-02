namespace EventTicket.Application.Features.CheckIn.Dtos;

/// <summary>What the door shows after a successful admission.</summary>
public sealed record CheckInResultDto(
    Guid Id,
    Guid TicketId,
    Guid EventId,
    string EventTitle,
    string TicketNumber,
    string ParticipantName,
    DateTimeOffset CheckedInDate);
