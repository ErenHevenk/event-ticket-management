using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Rules;
using FluentValidation;

namespace EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;

public sealed class UpdateCurrentUserCommandValidator : AbstractValidator<UpdateCurrentUserCommand>
{
    public UpdateCurrentUserCommandValidator(IDateTimeProvider clock)
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(256);

        RuleFor(command => command.DateOfBirth)
            .Must(dateOfBirth => ProfileRules.IsPlausibleDateOfBirth(
                dateOfBirth!.Value, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime)))
            .When(command => command.DateOfBirth is not null)
            .WithMessage($"Date of birth must be in the past and at least {ProfileRules.MinimumAge} years ago.");

        RuleFor(command => command.NationalIdNumber)
            .MaximumLength(50);
    }
}
