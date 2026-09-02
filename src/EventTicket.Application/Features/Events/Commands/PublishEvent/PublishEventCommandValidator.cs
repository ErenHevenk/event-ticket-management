using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.PublishEvent;

public sealed class PublishEventCommandValidator : AbstractValidator<PublishEventCommand>
{
    public PublishEventCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
    }
}
