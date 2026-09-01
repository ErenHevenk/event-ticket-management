using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Feedback.Queries.GetEventFeedbackSummaryStats;

public sealed class GetEventFeedbackSummaryStatsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetEventFeedbackSummaryStatsQuery, FeedbackSummaryStatsDto>
{
    public async Task<FeedbackSummaryStatsDto> Handle(
        GetEventFeedbackSummaryStatsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only read feedback for your own events.");
        }

        // One grouped round trip instead of six counts.
        var buckets = await context.Feedbacks
            .AsNoTracking()
            .Where(feedback => feedback.EventId == request.EventId)
            .GroupBy(feedback => feedback.Rating)
            .Select(group => new { Rating = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        // Every star from 1 to 5 is present even at zero, so the chart keeps its shape
        // instead of collapsing to whichever ratings happen to exist.
        var distribution = Enumerable
            .Range(FeedbackRules.MinRating, FeedbackRules.MaxRating - FeedbackRules.MinRating + 1)
            .ToDictionary(
                star => star,
                star => buckets.FirstOrDefault(bucket => bucket.Rating == star)?.Count ?? 0);

        var totalCount = buckets.Sum(bucket => bucket.Count);

        var averageRating = totalCount == 0
            ? 0d
            : Math.Round(
                buckets.Sum(bucket => (double)bucket.Rating * bucket.Count) / totalCount,
                2,
                MidpointRounding.AwayFromZero);

        return new FeedbackSummaryStatsDto(request.EventId, totalCount, averageRating, distribution);
    }
}
