using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Feedback.Commands.SubmitFeedback;

public sealed class SubmitFeedbackCommandValidator : AbstractValidator<SubmitFeedbackCommand>
{
    public SubmitFeedbackCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();

        RuleFor(command => command.Rating)
            .InclusiveBetween(FeedbackRules.MinRating, FeedbackRules.MaxRating);

        RuleFor(command => command.Comment)
            .MaximumLength(FeedbackRules.MaxCommentLength);
    }
}
