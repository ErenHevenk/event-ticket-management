using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Venues.Commands.UpdateVenue;

public sealed class UpdateVenueCommandValidator : AbstractValidator<UpdateVenueCommand>
{
    public UpdateVenueCommandValidator()
    {
        RuleFor(command => command.Id)
            .NotEmpty();

        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(VenueRules.MaxNameLength);

        RuleFor(command => command.Address)
            .NotEmpty()
            .MaximumLength(VenueRules.MaxAddressLength);

        RuleFor(command => command.City)
            .NotEmpty()
            .MaximumLength(VenueRules.MaxCityLength);

        RuleFor(command => command.Capacity)
            .GreaterThan(0);
    }
}
