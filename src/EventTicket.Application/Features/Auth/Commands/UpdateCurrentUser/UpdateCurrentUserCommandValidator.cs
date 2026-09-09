using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Enums;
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
            .WithErrorCode(ProfileErrorCodes.DateOfBirthImplausible)
            .WithMessage(
                $"Date of birth must be {ProfileRules.EarliestDateOfBirth.Year} or later, in the past, " +
                $"and at least {ProfileRules.MinimumAge} years ago.");

        // Blank means "leave the stored number alone" (see the command's own doc comment), so
        // there is nothing to check unless one was actually typed.
        When(command => !string.IsNullOrWhiteSpace(command.NationalIdNumber), () =>
        {
            // The two formats do not overlap, so which one applies has to be known before the
            // number can be judged at all - see ProfileRules.IsPlausibleIdentityNumber.
            RuleFor(command => command.Nationality)
                .NotNull()
                .WithErrorCode(ProfileErrorCodes.NationalityRequiredForIdentityNumber)
                .WithMessage("Choose a nationality so the identity number is checked against the right format.");

            RuleFor(command => command.NationalIdNumber)
                .Must(identityNumber => ProfileRules.IsPlausibleIdentityNumber(
                    identityNumber!.Trim(), Nationality.Turkiye))
                .When(command => command.Nationality == Nationality.Turkiye)
                .WithErrorCode(ProfileErrorCodes.TurkishIdentityNumberFormat)
                .WithMessage($"A TC kimlik number is {ProfileRules.TurkishIdentityNumberLength} digits.");

            RuleFor(command => command.NationalIdNumber)
                .Must((command, identityNumber) => ProfileRules.IsPlausibleIdentityNumber(
                    identityNumber!.Trim(), command.Nationality!.Value))
                .When(command => command.Nationality is not null and not Nationality.Turkiye)
                .WithErrorCode(ProfileErrorCodes.PassportNumberFormat)
                .WithMessage(
                    $"A passport number is {ProfileRules.PassportNumberMinimumLength} to " +
                    $"{ProfileRules.PassportNumberMaximumLength} letters and digits.");
        });
    }
}
