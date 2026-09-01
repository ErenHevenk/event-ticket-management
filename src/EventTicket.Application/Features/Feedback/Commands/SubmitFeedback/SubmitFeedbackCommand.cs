using EventTicket.Application.Features.Feedback.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Feedback.Commands.SubmitFeedback;

/// <summary>
/// A participant rates an event they attended. The participant is taken from the bearer
/// token, never from the request body, so nobody can review on somebody else's behalf.
/// </summary>
public sealed record SubmitFeedbackCommand(
    Guid EventId,
    int Rating,
    string? Comment) : IRequest<FeedbackDto>;
