using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

/// <summary>
/// The three conditions that decide whether a participant is allowed to rate an event,
/// plus the rating range itself. Kept together so the submit handler, the read model that
/// renders the form and the tests all agree on one answer.
/// </summary>
public static class FeedbackRules
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxCommentLength = 2000;

    /// <summary>Whole stars only, 1 through 5.</summary>
    public static bool IsRatingInRange(int rating) => rating is >= MinRating and <= MaxRating;

    /// <summary>Rule 9: nothing to review until the event has actually happened.</summary>
    public static bool IsEventReviewable(EventStatus status) => status is EventStatus.Completed;

    /// <summary>
    /// Rule 10: only someone who held a ticket may review. A cancelled ticket means they
    /// gave their seat back, so it does not earn a review either.
    /// </summary>
    public static bool HasAttendingTicket(TicketStatus? ticketStatus) =>
        ticketStatus is TicketStatus.Active or TicketStatus.CheckedIn;

    /// <summary>
    /// Every condition at once, for the read model that decides whether to enable the form.
    /// The submit handler still re-checks server-side; this is convenience, not the guard.
    /// </summary>
    public static bool CanSubmit(EventStatus eventStatus, TicketStatus? ticketStatus, bool alreadySubmitted) =>
        IsEventReviewable(eventStatus)
        && HasAttendingTicket(ticketStatus)
        && !alreadySubmitted;
}
