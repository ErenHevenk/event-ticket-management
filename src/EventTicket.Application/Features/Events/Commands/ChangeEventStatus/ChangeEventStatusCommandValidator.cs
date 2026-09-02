using EventTicket.Domain.Enums;
using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.ChangeEventStatus;

public sealed class ChangeEventStatusCommandValidator : AbstractValidator<ChangeEventStatusCommand>
{
    /// <summary>The transitions this command is allowed to be asked for at all.</summary>
    private static readonly EventStatus[] Reachable =
    [
        EventStatus.RegistrationClosed,
        EventStatus.Completed,
        EventStatus.Cancelled
    ];

    public ChangeEventStatusCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();

        RuleFor(command => command.TargetStatus)
            .Must(status => Reachable.Contains(status))
            .WithMessage(
                "This endpoint moves an event to RegistrationClosed, Completed or Cancelled. " +
                "Use the publish endpoint to publish one.");
    }
}
