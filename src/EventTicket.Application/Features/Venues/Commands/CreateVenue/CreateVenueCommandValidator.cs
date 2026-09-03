using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Venues.Commands.CreateVenue;

public sealed class CreateVenueCommandValidator : AbstractValidator<CreateVenueCommand>
{
    public CreateVenueCommandValidator()
    {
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
