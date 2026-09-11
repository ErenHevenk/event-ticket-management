using EventTicket.Application.Common.Models;

namespace EventTicket.Application.Features.Feedback.Dtos;

/// <summary>
/// What the event page needs to end with its reviews, in one call: the numbers over every
/// review, and a page of the ones that actually carry a sentence.
///
/// The two counts answer different questions and are both here on purpose.
/// <see cref="TotalCount"/> is how many people rated the event - the number the average is
/// computed over. <c>Comments.TotalCount</c> is how many of them also wrote something. A
/// rating with no comment belongs in the first and would be an empty card in the second.
/// </summary>
public sealed record PublicEventFeedbackDto(
    Guid EventId,
    int TotalCount,
    double AverageRating,
    IReadOnlyDictionary<int, int> RatingDistribution,
    PagedResult<PublicFeedbackDto> Comments);
