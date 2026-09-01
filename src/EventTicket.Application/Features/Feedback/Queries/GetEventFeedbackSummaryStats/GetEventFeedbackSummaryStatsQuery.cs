using EventTicket.Application.Features.Feedback.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Feedback.Queries.GetEventFeedbackSummaryStats;

/// <summary>Average rating, response count and star distribution for one event.</summary>
public sealed record GetEventFeedbackSummaryStatsQuery(Guid EventId)
    : IRequest<FeedbackSummaryStatsDto>;
