using FluentValidation;

namespace EventTicket.Application.Features.Favourites.Commands.AddFavourite;

public sealed class AddFavouriteCommandValidator : AbstractValidator<AddFavouriteCommand>
{
    public AddFavouriteCommandValidator()
    {
        RuleFor(command => command.EventId).NotEmpty();
    }
}
