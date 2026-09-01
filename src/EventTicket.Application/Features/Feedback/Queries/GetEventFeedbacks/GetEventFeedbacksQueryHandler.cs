using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Feedback.Queries.GetEventFeedbacks;

public sealed class GetEventFeedbacksQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetEventFeedbacksQuery, PagedResult<FeedbackDto>>
{
    public async Task<PagedResult<FeedbackDto>> Handle(
        GetEventFeedbacksQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        // Rule 11 - reviews of an event belong to the organizer who ran it.
        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only read feedback for your own events.");
        }

        var query = context.Feedbacks
            .AsNoTracking()
            .Where(feedback => feedback.EventId == request.EventId);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(feedback => feedback.CreatedDate)
            .ThenBy(feedback => feedback.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(feedback => new FeedbackDto(
                feedback.Id,
                feedback.EventId,
                feedback.UserId,
                feedback.User!.Name,
                feedback.Rating,
                feedback.Comment,
                feedback.CreatedDate))
            .ToListAsync(cancellationToken);

        return new PagedResult<FeedbackDto>(items, request.Page, request.PageSize, totalCount);
    }
}
