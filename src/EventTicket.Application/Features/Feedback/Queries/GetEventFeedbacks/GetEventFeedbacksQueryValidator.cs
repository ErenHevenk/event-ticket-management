using FluentValidation;

namespace EventTicket.Application.Features.Feedback.Queries.GetEventFeedbacks;

public sealed class GetEventFeedbacksQueryValidator : AbstractValidator<GetEventFeedbacksQuery>
{
    public GetEventFeedbacksQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
