using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One ticket in full, including the QR image the door scans.</summary>
public sealed record TicketDetailsDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    string TicketNumber,
    string QrCodeImage,
    TicketStatus Status,
    DateTimeOffset CreatedDate);
