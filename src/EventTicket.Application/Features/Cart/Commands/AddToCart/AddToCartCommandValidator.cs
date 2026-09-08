using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Cart.Commands.AddToCart;

public sealed class AddToCartCommandValidator : AbstractValidator<AddToCartCommand>
{
    public AddToCartCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();

        // The bound on what one request may add. The bound on what the *line* ends up holding is
        // the handler's, because it needs to know what is already there.
        RuleFor(command => command.Quantity)
            .InclusiveBetween(CartRules.MinQuantityPerLine, CartRules.MaxQuantityPerLine);
    }
}
