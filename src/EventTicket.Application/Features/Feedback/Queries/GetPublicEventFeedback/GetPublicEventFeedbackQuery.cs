using EventTicket.Application.Features.Feedback.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Feedback.Queries.GetPublicEventFeedback;

/// <summary>
/// The reviews underneath an event page, newest first, for anybody at all - signed in or not.
/// The organizer's own list is <c>GetEventFeedbacksQuery</c>; this one carries a different
/// shape rather than the same one with a role check taken off it (ADR-0509).
/// </summary>
public sealed record GetPublicEventFeedbackQuery(
    Guid EventId,
    int Page = 1,
    int PageSize = 20) : IRequest<PublicEventFeedbackDto>;
