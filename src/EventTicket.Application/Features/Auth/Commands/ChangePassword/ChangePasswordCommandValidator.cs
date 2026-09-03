using FluentValidation;

namespace EventTicket.Application.Features.Auth.Commands.ChangePassword;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(command => command.CurrentPassword)
            .NotEmpty();

        // Mirrors RegisterCommandValidator's rule for the same reason: whatever the new
        // password has to satisfy, the caller should hear about it here, not after the round
        // trip that RegisterCommand's own rule already spares the sign-up form.
        RuleFor(command => command.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("'New Password' must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("'New Password' must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("'New Password' must contain at least one digit.");
    }
}
