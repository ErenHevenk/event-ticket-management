using FluentValidation;

namespace EventTicket.Application.Features.Favourites.Commands.RemoveFavourite;

public sealed class RemoveFavouriteCommandValidator : AbstractValidator<RemoveFavouriteCommand>
{
    public RemoveFavouriteCommandValidator()
    {
        RuleFor(command => command.EventId).NotEmpty();
    }
}
