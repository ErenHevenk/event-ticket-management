using FluentValidation;

namespace EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;

public sealed class JoinWaitlistCommandValidator : AbstractValidator<JoinWaitlistCommand>
{
    public JoinWaitlistCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();
    }
}
