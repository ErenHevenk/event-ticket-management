using FluentValidation;

namespace EventTicket.Application.Features.Waitlist.Commands.LeaveWaitlist;

public sealed class LeaveWaitlistCommandValidator : AbstractValidator<LeaveWaitlistCommand>
{
    public LeaveWaitlistCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();
    }
}
