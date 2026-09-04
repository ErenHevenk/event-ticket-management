using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.RejectEvent;

public sealed class RejectEventCommandValidator : AbstractValidator<RejectEventCommand>
{
    public RejectEventCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();

        RuleFor(command => command.Reason)
            .NotEmpty()
            .MaximumLength(EventRules.MaxRejectionReasonLength);
    }
}
