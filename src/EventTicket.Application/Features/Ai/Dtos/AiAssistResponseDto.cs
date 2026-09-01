namespace EventTicket.Application.Features.Ai.Dtos;

/// <summary>
/// What an assist endpoint returns. It is deliberately a 200 in both directions: asking for
/// help and not getting it is an ordinary outcome, so the screen shows a note and the
/// organizer carries on typing rather than meeting an error page.
/// </summary>
public sealed record AiAssistResponseDto(
    bool Success,
    string? Text,
    string? FailureReason)
{
    public static AiAssistResponseDto From(AiResult result) =>
        new(result.IsSuccess, result.Text, result.FailureReason?.ToString());
}
