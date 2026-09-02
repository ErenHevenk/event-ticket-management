using FluentValidation;

namespace EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;

public sealed class UpdateCurrentUserCommandValidator : AbstractValidator<UpdateCurrentUserCommand>
{
    public UpdateCurrentUserCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}
