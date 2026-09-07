using FluentValidation;

namespace EventTicket.Application.Features.Auth.Commands.ResetPassword;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(command => command.Token)
            .NotEmpty();

        // Mirrors RegisterCommandValidator's rule, same reason ChangePasswordCommandValidator
        // gives: whatever a new password has to satisfy, the caller hears about it here.
        RuleFor(command => command.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("'New Password' must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("'New Password' must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("'New Password' must contain at least one digit.");
    }
}
