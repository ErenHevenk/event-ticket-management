using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Feedback.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Feedback.Queries.GetEventFeedbacks;

/// <summary>
/// The comment list behind an organizer's feedback screen, newest first.
/// Readable by the event's own organizer and by an admin.
/// </summary>
public sealed record GetEventFeedbacksQuery(
    Guid EventId,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<FeedbackDto>>;
