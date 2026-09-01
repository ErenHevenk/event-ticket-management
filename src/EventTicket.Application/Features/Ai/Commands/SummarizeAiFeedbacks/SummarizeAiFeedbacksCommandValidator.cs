using FluentValidation;

namespace EventTicket.Application.Features.Ai.Commands.SummarizeAiFeedbacks;

public sealed class SummarizeAiFeedbacksCommandValidator : AbstractValidator<SummarizeAiFeedbacksCommand>
{
    public SummarizeAiFeedbacksCommandValidator()
    {
        RuleFor(command => command.EventId).NotEmpty();
    }
}
