namespace EventTicket.Application.Features.Feedback.Dtos;

/// <summary>One participant's review as the organizer's screen shows it.</summary>
public sealed record FeedbackDto(
    Guid Id,
    Guid EventId,
    Guid UserId,
    string UserName,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedDate);
