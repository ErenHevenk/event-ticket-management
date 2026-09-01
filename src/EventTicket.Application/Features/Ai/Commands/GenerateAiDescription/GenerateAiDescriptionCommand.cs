using EventTicket.Application.Features.Ai.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;

/// <summary>
/// Asks for a draft description while an organizer is filling in the event form.
/// Nothing here is persisted: the text goes back to the form, the organizer edits it, and
/// saving the event is a separate, deliberate action.
///
/// The fields are the fields the form has. There is no free-text prompt parameter, because
/// the browser is not allowed to decide what gets asked.
/// </summary>
public sealed record GenerateAiDescriptionCommand(
    string Title,
    string Category,
    string? TargetAudience,
    int? DurationHours,
    string? Notes) : IRequest<AiAssistResponseDto>;
