using FluentValidation;

namespace EventTicket.Application.Features.Cart.Commands.RemoveFromCart;

public sealed class RemoveFromCartCommandValidator : AbstractValidator<RemoveFromCartCommand>
{
    public RemoveFromCartCommandValidator()
    {
        RuleFor(command => command.EventId)
            .NotEmpty();
    }
}
