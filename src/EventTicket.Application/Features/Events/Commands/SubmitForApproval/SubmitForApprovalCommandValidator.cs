using FluentValidation;

namespace EventTicket.Application.Features.Events.Commands.SubmitForApproval;

public sealed class SubmitForApprovalCommandValidator : AbstractValidator<SubmitForApprovalCommand>
{
    public SubmitForApprovalCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
    }
}
