namespace EventTicket.Application.Features.Feedback.Dtos;

/// <summary>
/// The numeric side of an event's feedback: how many people answered, what they averaged,
/// and how the stars are spread. Computed in the database, never in the model.
/// </summary>
public sealed record FeedbackSummaryStatsDto(
    Guid EventId,
    int TotalCount,
    double AverageRating,
    IReadOnlyDictionary<int, int> RatingDistribution);
