using FluentValidation;

namespace EventTicket.Application.Features.Feedback.Queries.GetPublicEventFeedback;

public sealed class GetPublicEventFeedbackQueryValidator
    : AbstractValidator<GetPublicEventFeedbackQuery>
{
    public GetPublicEventFeedbackQueryValidator()
    {
        RuleFor(query => query.EventId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}
