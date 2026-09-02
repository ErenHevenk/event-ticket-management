using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One ticket in full, including the attendee it was issued to and the QR image the door scans.</summary>
public sealed record TicketDetailsDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    string TicketNumber,
    string AttendeeName,
    string QrCodeImage,
    TicketStatus Status,
    DateTimeOffset CreatedDate);
