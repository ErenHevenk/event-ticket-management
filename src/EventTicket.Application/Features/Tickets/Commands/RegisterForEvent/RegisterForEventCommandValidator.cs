using FluentValidation;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

public sealed class RegisterForEventCommandValidator : AbstractValidator<RegisterForEventCommand>
{
    public RegisterForEventCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();

        // Same rule as checkout's, for the same reason (#155): the caller is one person.
        RuleFor(command => command.Attendees)
            .Must(attendees => attendees.Count(attendee => attendee.ForSelf) <= 1)
            .WithMessage("At most one attendee per event can be marked as you.");
    }
}
