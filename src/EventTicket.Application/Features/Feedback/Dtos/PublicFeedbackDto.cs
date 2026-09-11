namespace EventTicket.Application.Features.Feedback.Dtos;

/// <summary>
/// One review as the event page shows it to anybody at all: the rating, what was written,
/// when, and the display name it was left under.
///
/// Deliberately narrower than <see cref="FeedbackDto"/>, which is the organizer's shape.
/// There is no <c>UserId</c> here: nothing on a public page needs it and it is a handle to a
/// person that would then be readable without an account at all (ADR-0509).
/// </summary>
public sealed record PublicFeedbackDto(
    Guid Id,
    string AuthorName,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedDate);
