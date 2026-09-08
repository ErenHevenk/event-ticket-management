using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One row of "my tickets". No QR image - that is one extra request, on the ticket the participant actually opens.</summary>
public sealed record TicketListItemDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,
    string TicketNumber,

    /// <summary>Who this ticket is for - the account holder unless it was registered for a friend.</summary>
    string AttendeeName,
    TicketStatus Status,
    DateTimeOffset CreatedDate);
