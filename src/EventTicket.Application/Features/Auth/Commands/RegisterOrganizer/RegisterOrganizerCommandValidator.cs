using FluentValidation;

namespace EventTicket.Application.Features.Auth.Commands.RegisterOrganizer;

public sealed class RegisterOrganizerCommandValidator : AbstractValidator<RegisterOrganizerCommand>
{
    public RegisterOrganizerCommandValidator()
    {
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(150);

        RuleFor(command => command.OrganizationName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(command => command.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(command => command.Phone)
            .NotEmpty()
            .MaximumLength(30)
            .Matches(@"^[0-9+()\-\s]{7,30}$")
            .WithMessage("'Phone' must be a valid phone number.");

        RuleFor(command => command.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("'Password' must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("'Password' must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("'Password' must contain at least one digit.");
    }
}
