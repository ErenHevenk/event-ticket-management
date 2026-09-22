using FluentValidation;

namespace EventTicket.Application.Features.Organizers.Commands.ApproveOrganizer;

public sealed class ApproveOrganizerCommandValidator : AbstractValidator<ApproveOrganizerCommand>
{
    public ApproveOrganizerCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
    }
}
