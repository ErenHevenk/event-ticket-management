using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

public sealed class RegisterForEventCommandValidator : AbstractValidator<RegisterForEventCommand>
{
    public RegisterForEventCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();

        // An empty list stays legal - it means one unattributed ticket, exactly as the
        // command's own doc comment says. Only an upper bound is needed here: the real
        // personal-cap and capacity checks still happen under the event row lock in
        // TicketRegistrar.ValidateAndIssueAsync. Bounded by the personal cap itself, not
        // CartRules.MaxQuantityPerLine (the same number today, but the wrong reason to cite
        // here): a party above it can never succeed regardless of what a cart line allows, so
        // refusing it before the handler loses nothing.
        RuleFor(command => command.Attendees.Count)
            .LessThanOrEqualTo(TicketRules.MaxTicketsPerPersonPerEvent)
            .WithMessage($"A registration may not claim more than {TicketRules.MaxTicketsPerPersonPerEvent} seats.");
    }
}
