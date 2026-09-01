using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;

public sealed class GenerateAiDescriptionCommandHandler(IAiService aiService)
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

        return AiAssistResponseDto.From(result);
    }
}
