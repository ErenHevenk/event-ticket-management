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
        // TicketRegistrar.ValidateAndIssueAsync, same as CheckoutCommandValidator already
        // bounds a checkout line - this closes the one door that was still unbounded, so an
        // arbitrarily large Attendees array can't reach the handler at all.
        RuleFor(command => command.Attendees.Count)
            .LessThanOrEqualTo(CartRules.MaxQuantityPerLine)
            .WithMessage($"A registration may not claim more than {CartRules.MaxQuantityPerLine} seats.");

        // An empty list stays legal - it means one unattributed ticket, exactly as the
        // command's own doc comment says. Only an upper bound is needed here: the real
        // personal-cap and capacity checks still happen under the event row lock in
        // TicketRegistrar.ValidateAndIssueAsync, same as CheckoutCommandValidator already
        // bounds a checkout line - this closes the one door that was still unbounded, so an
        // arbitrarily large Attendees array can't reach the handler at all.
    }
}
