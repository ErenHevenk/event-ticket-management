using FluentValidation;

namespace EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;

public sealed class ValidateAndCheckInCommandValidator : AbstractValidator<ValidateAndCheckInCommand>
{
    public ValidateAndCheckInCommandValidator()
    {
        RuleFor(command => command.QrToken)
            .NotEmpty()
            .MaximumLength(128);
    }
}
