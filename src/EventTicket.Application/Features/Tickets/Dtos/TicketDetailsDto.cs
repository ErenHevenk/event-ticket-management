using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One ticket in full, including the attendee it was issued to and the QR image the door scans.</summary>
public sealed record TicketDetailsDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    string EventCategory,

    /// <summary>
    /// The category's slug, or null for one an Admin typed. The reveal scene keys on this
    /// rather than on the name, which is translated on screen (ADR-0208).
    /// </summary>
    string? EventCategorySlug,

    /// <summary>The organizer's own photo for this event, or null if none was uploaded.</summary>
    string? EventImageUrl,

    /// <summary>Where to go. The name is what people navigate by; the address is what they paste into a map.</summary>
    string VenueName,
    string VenueAddress,
    string VenueCity,
    string TicketNumber,
    string AttendeeName,

    /// <summary>Null unless the event asked for it, or the ticket predates attendee details.</summary>
    DateOnly? AttendeeDateOfBirth,
    Gender? AttendeeGender,
    Nationality? AttendeeNationality,

    /// <summary>Last four digits only, or null. The unmasked value never leaves the handler - see AttendeeIdentityMasking.</summary>
    string? AttendeeIdNumberMasked,
    string QrCodeImage,
    TicketStatus Status,
    DateTimeOffset CreatedDate,

    /// <summary>What this ticket cost, snapshotted at issue time - zero for a free registration.</summary>
    decimal PricePaid,

    /// <summary>Groups this ticket with every other one bought in the same checkout. Null for a free registration.</summary>
    Guid? PurchaseId);
