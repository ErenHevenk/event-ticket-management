using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;

public sealed class GenerateAiDescriptionCommandHandler(IAiService aiService, IAuditTrail auditTrail)
    : IRequestHandler<GenerateAiDescriptionCommand, AiAssistResponseDto>
{
    public async Task<AiAssistResponseDto> Handle(
        GenerateAiDescriptionCommand request,
        CancellationToken cancellationToken)
    {
        var prompt = new EventDescriptionPromptDto
        {
            Title = request.Title,
            Category = request.Category,
            TargetAudience = request.TargetAudience,
            DurationHours = request.DurationHours,
            Notes = request.Notes
        };

        var result = await aiService.GenerateEventDescriptionAsync(prompt, cancellationToken);

        // A provider that was reached and misbehaved is an external-service failure the brief
        // asks to be logged; a missing key or a successful draft is not. See AiAuditActions.
        // There is no entity id: nothing is saved until the organizer submits the form.
        if (AiAuditActions.ForOutcome(result.FailureReason) is { } action)
        {
            auditTrail.Record(action, AiAuditActions.EntityName, entityId: null);
        }

        return AiAssistResponseDto.From(result);
    }
}
