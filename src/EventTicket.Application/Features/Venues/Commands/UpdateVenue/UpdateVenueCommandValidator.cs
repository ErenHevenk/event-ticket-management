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

        // One of the 81, however it was capitalised or spelled (ADR-0210). A separate rule from
        // NotEmpty and with its own message: "City is required" and "Antalyaa is not a province"
        // are different problems, and one message for both tells the caller neither.
        //
        // The list is a closed set, so this is the same shape as the attendee field check in
        // #77: without it the column takes whatever string arrives, which is how the demo
        // database ended up holding 'advad'.
        RuleFor(command => command.City)
            .Must(city => TurkiyeProvinces.IsProvince(city))
            .When(command => !string.IsNullOrWhiteSpace(command.City))
            .WithMessage("'{PropertyValue}' is not one of the 81 provinces.");

        RuleFor(command => command.Capacity)
            .GreaterThan(0);
    }
}
