using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One ticket in full, including the attendee it was issued to and the QR image the door scans.</summary>
public sealed record TicketDetailsDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    string EventCategory,

    /// <summary>Where to go. The name is what people navigate by; the address is what they paste into a map.</summary>
    string VenueName,
    string VenueAddress,
    string VenueCity,
    string TicketNumber,
    string AttendeeName,
    string QrCodeImage,
    TicketStatus Status,
    DateTimeOffset CreatedDate);
