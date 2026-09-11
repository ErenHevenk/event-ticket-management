using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Tickets.Commands.Checkout;

public sealed class CheckoutCommandValidator : AbstractValidator<CheckoutCommand>
{
    public CheckoutCommandValidator()
    {
        RuleFor(command => command.Lines)
            .NotEmpty()
            .WithMessage("A checkout needs at least one line.");

        // Two lines for the same event would silently collapse into one in the handler, which
        // locks every *distinct* event once - a client sending the same event twice almost
        // certainly means "I meant to combine these," not "charge me for both," and the honest
        // answer is to say so rather than guess which line's attendees survive.
        RuleFor(command => command.Lines)
            .Must(lines => lines.Select(line => line.EventId).Distinct().Count() == lines.Count)
            .WithMessage("Each event may appear on at most one line.")
            .When(command => command.Lines.Count > 0);

        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.EventId).NotEmpty();

            // The same bound a cart line is held to (CartRules.MaxQuantityPerLine, now one
            // constant with this) - a line cannot ask for more attendees than the ten-ticket
            // personal cap could ever let it keep, whether or not the caller already holds
            // some of that cap elsewhere. The handler still checks the real cap, which also
            // counts what the caller already holds - this only rejects a line that could never
            // pass regardless.
            line.RuleFor(l => l.Attendees.Count)
                .InclusiveBetween(CartRules.MinQuantityPerLine, CartRules.MaxQuantityPerLine)
                .WithMessage(
                    $"A line must have between {CartRules.MinQuantityPerLine} and " +
                    $"{CartRules.MaxQuantityPerLine} attendees.");

            // The caller is one person (#155). Two entries on one event both claiming to be
            // them would put their identity on two tickets, one of them somebody else's - so
            // it is refused rather than guessed at. One per line, not one per order: the same
            // person can be at two different events.
            line.RuleFor(l => l.Attendees)
                .Must(attendees => attendees.Count(attendee => attendee.ForSelf) <= 1)
                .WithMessage("At most one attendee per event can be marked as you.");
        });
    }
}
