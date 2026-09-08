using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Cart.Commands.SetCartItemQuantity;

public sealed class SetCartItemQuantityCommandValidator : AbstractValidator<SetCartItemQuantityCommand>
{
    public SetCartItemQuantityCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();

        // Zero is not "remove the line" here. Deleting is its own verb, so a stepper that
        // reaches zero calls DELETE rather than relying on a quantity meaning something else.
        RuleFor(command => command.Quantity)
            .InclusiveBetween(CartRules.MinQuantityPerLine, CartRules.MaxQuantityPerLine);
    }
}
