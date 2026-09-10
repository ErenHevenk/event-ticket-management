using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.CreateEvent;

/// <summary>
/// The request's own consistency. Anything that needs a row from the database - does the
/// venue exist, does the event fit in it, is the room free - is the handler's job, because
/// those are answers about state rather than about the request.
///
/// The date rules are written per field rather than through
/// <see cref="EventRules.HasCoherentSchedule(DateTimeOffset, DateTimeOffset, DateTimeOffset, DateTimeOffset)"/>
/// so that a 400 names the field that is wrong instead of failing the whole object.
/// </summary>
public sealed class CreateEventCommandValidator : AbstractValidator<CreateEventCommand>
{
    public CreateEventCommandValidator()
    {
        RuleFor(command => command.VenueId).NotEmpty();
        RuleFor(command => command.CategoryId).NotEmpty();

        RuleFor(command => command.Title)
            .NotEmpty()
            .MaximumLength(EventRules.MaxTitleLength);

        RuleFor(command => command.Description)
            .MaximumLength(EventRules.MaxDescriptionLength);

        // Both photographs are required (ADR-0212). NotEmpty rather than a length rule alone:
        // an update that blanks one is a 400, not a silent null, and the two are separate rules
        // so a 400 names the photograph that is missing rather than "an image".
        //
        // NotEmpty treats a whitespace-only string as empty, so "   " is refused here and never
        // reaches the handler's Trimmed() - see the whitespace tests beside the empty ones.
        RuleFor(command => command.CoverImageUrl)
            .NotEmpty()
            .MaximumLength(EventRules.MaxImageUrlLength);

        RuleFor(command => command.PosterImageUrl)
            .NotEmpty()
            .MaximumLength(EventRules.MaxImageUrlLength);

        RuleFor(command => command.Capacity)
            .GreaterThan(0);

        // Zero is legal and means free, so this is GreaterThanOrEqualTo where capacity is
        // GreaterThan. Two decimal places because that is what the column stores - a price of
        // 10.005 would be silently rounded on the way in and the organizer would never be told.
        RuleFor(command => command.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage("A price cannot be negative. Zero means the event is free.");

        RuleFor(command => command.Price)
            .Must(price => decimal.Round(price, 2) == price)
            .WithMessage("A price can have at most two decimal places.");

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
