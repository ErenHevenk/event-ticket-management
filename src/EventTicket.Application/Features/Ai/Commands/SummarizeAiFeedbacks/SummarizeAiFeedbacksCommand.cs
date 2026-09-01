using EventTicket.Application.Features.Ai.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Ai.Commands.SummarizeAiFeedbacks;

/// <summary>
/// Condenses an event's comments for its organizer. The summary is produced on request and
/// returned for reading - it is not stored, and it never replaces or edits the comments,
/// which stay in the database exactly as participants wrote them.
/// </summary>
public sealed record SummarizeAiFeedbacksCommand(Guid EventId) : IRequest<AiAssistResponseDto>;
