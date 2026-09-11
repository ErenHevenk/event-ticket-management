using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Feedback.Queries.GetPublicEventFeedback;

public sealed class GetPublicEventFeedbackQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetPublicEventFeedbackQuery, PublicEventFeedbackDto>
{
    public async Task<PublicEventFeedbackDto> Handle(
        GetPublicEventFeedbackQuery request,
        CancellationToken cancellationToken)
    {
        var @event = await context.Events
            .AsNoTracking()
            .Where(e => e.Id == request.EventId)
            .Select(e => new { e.Status, e.OrganizerId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        // Rule 1, and the same door GetEventByIdQueryHandler leaves by. An event nobody has
        // approved does not exist as far as a stranger is concerned, so its reviews answer the
        // 404 an unknown id answers rather than a 403 - two different codes here would confirm
        // the draft exists. The user id is read as a nullable rather than through
        // RequireUserId(), because this read has no token to require.
        if (!EventRules.IsVisibleToParticipants(@event.Status))
        {
            if (currentUser.UserId is not { } userId
                || currentUser.Role is not { } role
                || !EventRules.CanBeManagedBy(@event.OrganizerId, userId, role))
            {
                throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);
            }
        }

        // One grouped round trip over every review, the way the organizer's summary does it.
        var buckets = await context.Feedbacks
            .AsNoTracking()
            .Where(feedback => feedback.EventId == request.EventId)
            .GroupBy(feedback => feedback.Rating)
            .Select(group => new { Rating = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        // Every star from 1 to 5 is present even at zero, so the distribution keeps its shape.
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

        // Only the reviews that carry a sentence. A rating on its own counts towards the
        // average above and would be an empty card down here. A whitespace-only comment is
        // stored as null by SubmitFeedbackCommandHandler, so this one test is enough.
        var commented = context.Feedbacks
            .AsNoTracking()
            .Where(feedback => feedback.EventId == request.EventId && feedback.Comment != null);

        var commentCount = await commented.CountAsync(cancellationToken);

        var comments = await commented
            .OrderByDescending(feedback => feedback.CreatedDate)
            .ThenBy(feedback => feedback.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(feedback => new PublicFeedbackDto(
                feedback.Id,
                feedback.User!.Name,
                feedback.Rating,
                feedback.Comment,
                feedback.CreatedDate))
            .ToListAsync(cancellationToken);

        return new PublicEventFeedbackDto(
            request.EventId,
            totalCount,
            averageRating,
            distribution,
            new PagedResult<PublicFeedbackDto>(
                comments, request.Page, request.PageSize, commentCount));
    }
}
