using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.ApproveEvent;

public sealed class ApproveEventCommandValidator : AbstractValidator<ApproveEventCommand>
{
    public ApproveEventCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
    }
}
