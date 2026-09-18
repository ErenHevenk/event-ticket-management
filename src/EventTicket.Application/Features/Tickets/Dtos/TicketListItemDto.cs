using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>One row of "my tickets". No QR image - that is one extra request, on the ticket the participant actually opens.</summary>
public sealed record TicketListItemDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTimeOffset EventStartDate,

    /// <summary>
    /// The cover, not the poster - this groups into a wide card per event, the same reason
    /// <c>EventListItemDto</c> and <c>FavouriteDto</c> both chose the cover for their own list
    /// rows (ADR-0212). Already in the same joined <c>Event</c> row <c>EventTitle</c> reads
    /// from, so this costs no extra query.
    /// </summary>
    string EventCoverImageUrl,

    /// <summary>
    /// Whether this ticket's own "leave a review" invitation can show at all - Completed is
    /// the only status FeedbackRules.IsEventReviewable ever allows. The submit itself still
    /// goes through the real eligibility check (ticket status, one review per participant);
    /// this is just enough for the list to decide whether the invitation belongs on this card.
    /// </summary>
    EventStatus EventStatus,
    string TicketNumber,

    /// <summary>Who this ticket is for - the account holder unless it was registered for a friend.</summary>
    string AttendeeName,
    TicketStatus Status,
    DateTimeOffset CreatedDate);
