using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.UpdateEvent;

public sealed class UpdateEventCommandValidator : AbstractValidator<UpdateEventCommand>
{
    public UpdateEventCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.VenueId).NotEmpty();
        RuleFor(command => command.CategoryId).NotEmpty();

        RuleFor(command => command.Title)
            .NotEmpty()
            .MaximumLength(EventRules.MaxTitleLength);

        RuleFor(command => command.Description)
            .MaximumLength(EventRules.MaxDescriptionLength);

        RuleFor(command => command.ImageUrl)
            .MaximumLength(EventRules.MaxImageUrlLength);

        RuleFor(command => command.Capacity)
            .GreaterThan(0);

        RuleFor(command => command.EndDate)
            .GreaterThan(command => command.StartDate)
            .WithMessage("An event must end after it starts.");

        RuleFor(command => command.RegistrationEndDate)
            .GreaterThan(command => command.RegistrationStartDate)
            .WithMessage("Registration must close after it opens.");

        RuleFor(command => command.RegistrationEndDate)
            .LessThanOrEqualTo(command => command.StartDate)
            .WithMessage("Registration cannot stay open after the event has started.");

        // A value outside the vocabulary would otherwise reach the database as a string
        // nobody can read back into the enum. Model binding accepts any number for an enum,
        // so this is the only thing standing between `"RequiredAttendeeFields": [99]` and a
        // row that breaks every later read of the event.
        RuleForEach(command => command.RequiredAttendeeFields)
            .IsInEnum()
            .WithMessage("'{PropertyValue}' is not an attendee detail that can be collected.");
    }
}
